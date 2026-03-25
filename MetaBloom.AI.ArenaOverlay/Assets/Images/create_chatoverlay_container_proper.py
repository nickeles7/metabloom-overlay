#!/usr/bin/env python3
"""
Create DPI variants of container-original.png for ChatOverlay
Maintains aspect ratio - either crops or uses as larger container
"""

import os
from PIL import Image

def create_chatoverlay_container_proper():
    """
    Create DPI variants maintaining aspect ratio
    """
    
    # Input image
    input_path = r"C:\Users\nicke\Desktop\MetaBloom-AI\MetaBloom.AI.ArenaOverlay\Assets\Images\container-original.png"
    
    # Open the original image
    try:
        img = Image.open(input_path)
        print(f"Opened image: {input_path}")
        print(f"Original size: {img.width}x{img.height}")
        print(f"Original aspect ratio: {img.width/img.height:.2f}:1")
        
        # Ensure it has alpha channel for transparency
        if img.mode != 'RGBA':
            img = img.convert('RGBA')
            
    except Exception as e:
        print(f"Error opening image: {e}")
        return
    
    # Calculate proper dimensions
    # The original is 1914x1276 (1.5:1 ratio)
    # ChatOverlay is 720x140 (5.14:1 ratio) 
    
    print("\n⚠️ ASPECT RATIO MISMATCH!")
    print(f"Original: 1914x1276 (1.5:1) - almost square")
    print(f"Target: 720x100 (7.2:1) - very wide")
    print("\nOptions:")
    print("1. Keep original ratio - ChatOverlay becomes 720x480")
    print("2. Crop the container to just use top/bottom borders")
    print("3. Use a different approach - slice borders and stretch center")
    
    # Option 1: Maintain aspect ratio (makes ChatOverlay taller)
    base_width = 720
    aspect_ratio = img.width / img.height
    base_height = int(base_width / aspect_ratio)  # Will be ~480px
    
    print(f"\n✅ Creating properly sized variants at {base_width}x{base_height}")
    
    # Define scale factors for Windows DPI
    scales = {
        "": 1.0,             # Base (100% - 96 DPI)
        ".scale-125": 1.25,  # 125% - 120 DPI
        ".scale-150": 1.5,   # 150% - 144 DPI
        ".scale-200": 2.0    # 200% - 192 DPI
    }
    
    # Output directory
    output_dir = r"C:\Users\nicke\Desktop\MetaBloom-AI\MetaBloom.AI.ArenaOverlay\Assets\Images\ChatOverlay"
    os.makedirs(output_dir, exist_ok=True)
    
    # Create each variant with proper aspect ratio
    for suffix, scale in scales.items():
        target_width = int(base_width * scale)
        target_height = int(base_height * scale)
        
        # Resize maintaining aspect ratio
        resized = img.resize((target_width, target_height), Image.Resampling.LANCZOS)
        
        # Save with proper aspect ratio
        output_name = f"chat-container-proper{suffix}.png"
        output_path = os.path.join(output_dir, output_name)
        resized.save(output_path, "PNG", optimize=True)
        
        scale_percent = int(scale * 100)
        print(f"Created {scale_percent}% variant: {output_name} ({target_width}x{target_height})")
    
    print(f"\n✅ Created variants with PROPER aspect ratio!")
    print(f"\n⚠️ NOTE: ChatOverlay height needs to be adjusted to ~{base_height}px")
    print("Or we need a different container image designed for wide aspect ratio")

if __name__ == "__main__":
    create_chatoverlay_container_proper()