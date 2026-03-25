using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace MetaBloom.AI.ArenaOverlay.Services.ControlPanel
{
    /// <summary>
    /// Manages secure storage of authentication credentials using Windows Credential Manager
    /// with encrypted file fallback for persistence across sessions
    /// </summary>
    public class CredentialService
    {
        private readonly ILogger<CredentialService> _logger;
        private readonly string _appDataPath;
        private readonly string _authFilePath;
        private const string CREDENTIAL_TARGET = "MetaBloom.AI.Firebase.Auth";

        #region Windows Credential Manager P/Invoke

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDENTIAL
        {
            public uint Flags;
            public uint Type;
            public IntPtr TargetName;
            public IntPtr Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public IntPtr TargetAlias;
            public IntPtr UserName;
        }

        private enum CRED_TYPE : uint
        {
            GENERIC = 1,
            DOMAIN_PASSWORD = 2,
            DOMAIN_CERTIFICATE = 3,
            DOMAIN_VISIBLE_PASSWORD = 4,
            GENERIC_CERTIFICATE = 5,
            DOMAIN_EXTENDED = 6,
            MAXIMUM = 7,
            MAXIMUM_EX = 1007
        }

        private enum CRED_PERSIST : uint
        {
            SESSION = 1,
            LOCAL_MACHINE = 2,
            ENTERPRISE = 3
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredWrite(ref CREDENTIAL credential, uint flags);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredRead(string target, CRED_TYPE type, uint reserved, out IntPtr credentialPtr);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool CredFree(IntPtr credential);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredDelete(string target, CRED_TYPE type, uint reserved);

        #endregion

        public CredentialService(ILogger<CredentialService> logger)
        {
            _logger = logger;

            // Set up AppData path for fallback storage
            _appDataPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "MetaBloom", "Auth");
            _authFilePath = Path.Combine(_appDataPath, ".credentials");

            // Ensure directory exists
            Directory.CreateDirectory(_appDataPath);

            _logger.LogInformation("CredentialService initialized with path: {Path}", _appDataPath);
        }

        /// <summary>
        /// Stores authentication credentials securely
        /// </summary>
        public async Task<bool> StoreCredentialsAsync(
            string refreshToken,
            string idToken,
            string userId,
            string email)
        {
            try
            {
                _logger.LogInformation("Storing credentials for user: {Email}", email);

                // Store in Windows Credential Manager
                var credStored = StoreInCredentialManager(refreshToken, email);

                // Also store encrypted in AppData as fallback
                var fileStored = await StoreInEncryptedFileAsync(refreshToken, idToken, userId, email);

                if (credStored || fileStored)
                {
                    _logger.LogInformation("Credentials stored successfully (CredMgr: {Cred}, File: {File})",
                        credStored, fileStored);
                    return true;
                }

                _logger.LogWarning("Failed to store credentials in any location");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error storing credentials");
                return false;
            }
        }

        /// <summary>
        /// Retrieves stored credentials if available
        /// </summary>
        public async Task<StoredCredentials> GetStoredCredentialsAsync()
        {
            try
            {
                // Try Windows Credential Manager first
                var credMgrResult = GetFromCredentialManager();
                if (credMgrResult != null)
                {
                    _logger.LogInformation("Retrieved credentials from Windows Credential Manager");
                    return credMgrResult;
                }

                // Fallback to encrypted file
                var fileResult = await GetFromEncryptedFileAsync();
                if (fileResult != null)
                {
                    _logger.LogInformation("Retrieved credentials from encrypted file");
                    return fileResult;
                }

                _logger.LogDebug("No stored credentials found");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving stored credentials");
                return null;
            }
        }

        /// <summary>
        /// Clears all stored credentials
        /// </summary>
        public async Task ClearCredentialsAsync()
        {
            try
            {
                _logger.LogInformation("Clearing stored credentials");

                // Clear from Credential Manager
                try
                {
                    CredDelete(CREDENTIAL_TARGET, CRED_TYPE.GENERIC, 0);
                    _logger.LogDebug("Cleared credentials from Windows Credential Manager");
                }
                catch { }

                // Clear encrypted file
                if (File.Exists(_authFilePath))
                {
                    File.Delete(_authFilePath);
                    _logger.LogDebug("Deleted encrypted credentials file");
                }

                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error clearing credentials");
            }
        }

        private bool StoreInCredentialManager(string refreshToken, string email)
        {
            IntPtr targetName = IntPtr.Zero;
            IntPtr userName = IntPtr.Zero;
            IntPtr credentialBlob = IntPtr.Zero;

            try
            {
                targetName = Marshal.StringToHGlobalUni(CREDENTIAL_TARGET);
                userName = Marshal.StringToHGlobalUni(email);

                var tokenBytes = Encoding.Unicode.GetBytes(refreshToken);
                credentialBlob = Marshal.AllocHGlobal(tokenBytes.Length);
                Marshal.Copy(tokenBytes, 0, credentialBlob, tokenBytes.Length);

                var credential = new CREDENTIAL
                {
                    Type = (uint)CRED_TYPE.GENERIC,
                    TargetName = targetName,
                    UserName = userName,
                    CredentialBlob = credentialBlob,
                    CredentialBlobSize = (uint)tokenBytes.Length,
                    Persist = (uint)CRED_PERSIST.LOCAL_MACHINE,
                    Comment = IntPtr.Zero,
                    Flags = 0,
                    AttributeCount = 0,
                    Attributes = IntPtr.Zero,
                    TargetAlias = IntPtr.Zero
                };

                return CredWrite(ref credential, 0);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to store in Credential Manager");
                return false;
            }
            finally
            {
                if (targetName != IntPtr.Zero) Marshal.FreeHGlobal(targetName);
                if (userName != IntPtr.Zero) Marshal.FreeHGlobal(userName);
                if (credentialBlob != IntPtr.Zero) Marshal.FreeHGlobal(credentialBlob);
            }
        }

        private StoredCredentials GetFromCredentialManager()
        {
            IntPtr credentialPtr = IntPtr.Zero;
            try
            {
                if (CredRead(CREDENTIAL_TARGET, CRED_TYPE.GENERIC, 0, out credentialPtr))
                {
                    var credential = Marshal.PtrToStructure<CREDENTIAL>(credentialPtr);

                    var tokenBytes = new byte[credential.CredentialBlobSize];
                    Marshal.Copy(credential.CredentialBlob, tokenBytes, 0, (int)credential.CredentialBlobSize);
                    var refreshToken = Encoding.Unicode.GetString(tokenBytes);

                    var email = Marshal.PtrToStringUni(credential.UserName);

                    return new StoredCredentials
                    {
                        RefreshToken = refreshToken,
                        Email = email
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to read from Credential Manager");
            }
            finally
            {
                if (credentialPtr != IntPtr.Zero)
                    CredFree(credentialPtr);
            }

            return null;
        }

        private async Task<bool> StoreInEncryptedFileAsync(
            string refreshToken,
            string idToken,
            string userId,
            string email)
        {
            try
            {
                var data = new
                {
                    refreshToken,
                    idToken,
                    userId,
                    email,
                    storedAt = DateTime.UtcNow
                };

                var json = JsonConvert.SerializeObject(data);
                var jsonBytes = Encoding.UTF8.GetBytes(json);

                // Encrypt using Windows Data Protection API
                var encrypted = ProtectedData.Protect(jsonBytes, null, DataProtectionScope.CurrentUser);

                await File.WriteAllBytesAsync(_authFilePath, encrypted);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to store in encrypted file");
                return false;
            }
        }

        private async Task<StoredCredentials> GetFromEncryptedFileAsync()
        {
            try
            {
                if (!File.Exists(_authFilePath))
                    return null;

                var encrypted = await File.ReadAllBytesAsync(_authFilePath);
                var decrypted = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                var json = Encoding.UTF8.GetString(decrypted);

                dynamic data = JsonConvert.DeserializeObject(json);

                // Check if credentials are too old (> 30 days)
                DateTime storedAt = data.storedAt;
                if ((DateTime.UtcNow - storedAt).TotalDays > 30)
                {
                    _logger.LogWarning("Stored credentials are expired (> 30 days old)");
                    return null;
                }

                return new StoredCredentials
                {
                    RefreshToken = data.refreshToken,
                    IdToken = data.idToken,
                    UserId = data.userId,
                    Email = data.email
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to read from encrypted file");
                return null;
            }
        }
    }

    /// <summary>
    /// Container for retrieved credentials
    /// </summary>
    public class StoredCredentials
    {
        public string RefreshToken { get; set; }
        public string IdToken { get; set; }
        public string UserId { get; set; }
        public string Email { get; set; }
    }
}