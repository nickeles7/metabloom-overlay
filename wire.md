TASK:
Harden authentication and enforce gating across the Control Panel shell. Keep it UI-first with fake services (no real network). Write/modify files on disk and confirm each write (path + byte count). Build after changes and report result.

SCOPE
- Persist session locally (email + subscription) and restore on startup.
- Enforce navigation gating:
  - MetaForgeAI enabled only when Authenticated && Subscription == Premium.
  - Settings always accessible.
  - Profile subnav (Runs, Stats) visible only when Authenticated.
- Auto-restore on launch:
  - If a saved session exists, set AuthStore to Authenticated and refresh subscription via IAuthService (fake).
  - If no session, land on Profile/Login.
- Clean sign-out:
  - Clear persisted session.
  - Set AuthStore to Unauthenticated and redirect to Profile/Login.

FILES & CHANGES (WRITE TO DISK)

1) Services/ControlPanel/ISessionStore.cs
   - Methods:
     Task SaveAsync(string email, SubscriptionStatus sub, CancellationToken ct)
     Task<(bool hasSession, string email, SubscriptionStatus sub)> LoadAsync(CancellationToken ct)
     Task ClearAsync(CancellationToken ct)

2) Services/ControlPanel/FileSessionStore.cs
   - Implements ISessionStore
   - Persist to %LOCALAPPDATA%\MetaBloom\controlpanel\session.json (use Newtonsoft.Json)
   - Ensure folder creation; handle IO exceptions gracefully

3) Services/ControlPanel/IAuthService.cs (MODIFY)
   - Add Task<(bool ok, SubscriptionStatus sub)> TryRestoreAsync(string email, CancellationToken ct)
   - Default fake behavior: treat restore as success and return sub from previous save; if unknown, Free

4) Services/ControlPanel/FakeAuthService.cs (MODIFY)
   - Implement TryRestoreAsync
   - Keep LoginAsync/GetSubscriptionAsync as already defined; log via Serilog

5) ViewModels/ControlPanel/Auth/AuthStore.cs (MODIFY)
   - Inject ISessionStore
   - On SetAuthenticated(email, sub): await ISessionStore.SaveAsync(...)
   - On SetUnauthenticated(): await ISessionStore.ClearAsync()
   - Add async InitAsync() to try load from ISessionStore, set Status accordingly

6) ViewModels/ControlPanel/ShellViewModel.cs (MODIFY)
   - Inject AuthStore and IAuthService
   - On startup (constructor or InitAsync invoked from App): 
     - await AuthStore.InitAsync()
     - If Authenticated → refresh sub with IAuthService.TryRestoreAsync(AuthStore.UserEmail)
   - Computed:
     bool CanUseMetaForge => AuthStore.Status == Authenticated && AuthStore.Subscription == Premium
     bool ShowRunsStats => AuthStore.Status == Authenticated
   - Navigation enforcement:
     - If user selects MetaForgeAI and !CanUseMetaForge → redirect to Profile
     - Raise PropertyChanged for nav bindings to update enabled states

7) Views/Controls/PrimaryNav.xaml (MODIFY)
   - Bind IsEnabled on MetaForgeAI tab to CanUseMetaForge
   - Tooltip: “Login + Premium required” when disabled

8) Views/Controls/SubNav.xaml (MODIFY)
   - Bind visibility of Profile sub-items (Runs, Stats) to ShowRunsStats

9) App.xaml.cs (DI REGISTRATION)
   - services.AddSingleton<ISessionStore, FileSessionStore>();
   - Ensure AuthStore and IAuthService are already registered
   - After building ServiceProvider, run an async init for AuthStore (e.g., using Dispatcher to await InitAsync before showing ShellWindow)

QUALITY
- First launch: if no session → Profile/Login. If session exists → lands in Profile/Account and MetaForgeAI is enabled only if Premium.
- Sign out clears session and returns to Login.
- App restarts remember session correctly.
- No crashes on missing or corrupt session.json; resets gracefully.
- DPI/resize and theming unchanged.

CONSTRAINTS
- Fake services only; no real HTTP.
- MVVM; minimal code-behind.
- Use existing theme tokens; no hardcoded colors.

OUTPUT
- Do NOT dump full file contents.
- Confirm each file write and .csproj update, then build. Report build result and PAUSE.
