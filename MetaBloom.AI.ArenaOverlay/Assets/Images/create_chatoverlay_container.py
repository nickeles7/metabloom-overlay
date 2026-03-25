#!/usr/bin/env python3
"""
Create DPI variants of container-original.png specifically for ChatOverlay
Maintains aspect ratio and creates proper border image
"""

import os
from PIL import Image

def create_chatoverlay_container_variants():
    """
    Create DPI variants of the container for ChatOverlay (720x100 base)
    """
    
    # Input image
    input_path = r"C:\Users\nicke\Desktop\MetaBloom-AI\MetaBloom.AI.ArenaOverlay\Assets\Images\container-original.png"
    
    # Open the original image
    try:
        img = Image.open(input_path)
        print(f"Opened image: {input_path}")
        print(f"Original size: {img.width}x{img.height}")
        
        # Ensure it has alpha channel for transparency
        if img.mode != 'RGBA':
            img = img.convert('RGBA')
            
    except Exception as e:
        print(f"Error opening image: {e}")
        return
    
    # ChatOverlay target dimensions
    base_width = 720
    base_height = 100
    
    print(f"\nCreating ChatOverlay container variants")
    print(f"Target base size: {base_width}x{base_height}")
    
    # Define scale factors for Windows DPI
    scales = {
        "": 1.0,             # Base (100% - 96 DPI)
        ".scale-125": 1.25,  # 125% - 120 DPI
        ".scale-150": 1.5,   # 150% - 144 DPI
        ".scale-200": 2.0    # 200% - 192 DPI
    }
    
    # Output directory
    output_dir = r"C:\Users\nicke\Desktop\MetaBloom-AI\MetaBloom.AI.ArenaOverlay\Assets\Images\ChatOverlay"
    
    # Create output directory if it doesn't exist
    os.makedirs(output_dir, exist_ok=True)
    
    # Create each variant
    for suffix, scale in scales.items():
        target_width = int(base_width * scale)
        target_height = int(base_height * scale)
        
        # Resize the container to target dimensions
        # Using LANCZOS for high quality scaling
        resized = img.resize((target_width, target_height), Image.Resampling.LANCZOS)
        
        # Build output filename
        output_name = f"chat-container{suffix}.png"
        output_path = os.path.join(output_dir, output_name)
        
        # Save with optimization
        resized.save(output_path, "PNG", optimize=True)
        
        scale_percent = int(scale * 100)
        print(f"Created {scale_percent}% variant: {output_name} ({target_width}x{target_height})")
    
    print(f"\n✅ Successfully created {len(scales)} DPI variants for ChatOverlay!")
    print("\nUsage in ChatOverlay.xaml:")
    print('<Image Source="pack://siteoforigin:,,,/Assets/Images/ChatOverlay/chat-container.png"/>')
    print("\nThe image will serve as the border with transparent center.")
    print("Use a Border element behind it to fill the center with a solid color.")

if __name__ == "__main__":
    create_chatoverlay_container_variants()