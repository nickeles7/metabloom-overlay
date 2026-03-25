#!/usr/bin/env python3
"""
Create DPI variants of container_chat.png for ChatOverlay
"""

import os
from PIL import Image

def create_dpi_variants():
    # Input image
    input_path = r"C:\Users\nicke\Desktop\MetaBloom-AI\MetaBloom.AI.ArenaOverlay\Assets\Images\container_chat.png"
    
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
    
    # Use original as base size
    base_width = img.width
    base_height = img.height
    
    print(f"\nCreating DPI variants at base size: {base_width}x{base_height}")
    
    # Define scale factors for Windows DPI
    scales = {
        "": 1.0,             # Base (100% - 96 DPI)
        ".scale-125": 1.25,  # 125% - 120 DPI
        ".scale-150": 1.5,   # 150% - 144 DPI
        ".scale-200": 2.0    # 200% - 192 DPI
    }
    
    # Output directory (same as input)
    output_dir = os.path.dirname(input_path)
    
    # Create each variant
    for suffix, scale in scales.items():
        if scale == 1.0:
            # For base version, just copy with standard name
            output_name = "container_chat.png"
            output_path = os.path.join(output_dir, output_name)
            img.save(output_path, "PNG", optimize=True)
            print(f"Created base variant: {output_name} ({base_width}x{base_height})")
        else:
            # Create scaled versions
            target_width = int(base_width * scale)
            target_height = int(base_height * scale)
            
            # Resize with high quality
            resized = img.resize((target_width, target_height), Image.Resampling.LANCZOS)
            
            # Save with scale suffix
            output_name = f"container_chat{suffix}.png"
            output_path = os.path.join(output_dir, output_name)
            resized.save(output_path, "PNG", optimize=True)
            
            scale_percent = int(scale * 100)
            print(f"Created {scale_percent}% variant: {output_name} ({target_width}x{target_height})")
    
    print(f"\n✅ Successfully created {len(scales)} DPI variants!")
    print("\nFiles created:")
    print("- container_chat.png (base)")
    print("- container_chat.scale-125.png")
    print("- container_chat.scale-150.png")
    print("- container_chat.scale-200.png")

if __name__ == "__main__":
    create_dpi_variants()