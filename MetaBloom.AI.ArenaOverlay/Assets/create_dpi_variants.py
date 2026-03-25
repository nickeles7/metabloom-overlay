#!/usr/bin/env python3
"""
Create DPI variants of an image for Windows scaling (100%, 125%, 150%, 200%)
Requires: pip install Pillow
"""

import os
from PIL import Image
import sys

def create_dpi_variants(input_path, base_width=None, output_name=None):
    """
    Create DPI variants of an image
    
    Args:
        input_path: Path to input image
        base_width: Target width for 100% scale (height maintains aspect ratio)
        output_name: Base name for output files (without extension)
    """
    
    # Open the original image
    try:
        img = Image.open(input_path)
        print(f"Opened image: {input_path}")
        print(f"Original size: {img.width}x{img.height}")
    except Exception as e:
        print(f"Error opening image: {e}")
        return
    
    # Determine output base name
    if output_name is None:
        output_name = os.path.splitext(os.path.basename(input_path))[0]
        # Remove dimensions from name if present
        if 'x' in output_name and any(c.isdigit() for c in output_name):
            # Extract just the base name (e.g., "chatoverlay" from "chatoverlay")
            import re
            match = re.match(r'([a-zA-Z]+)', output_name)
            if match:
                output_name = match.group(1)
    
    # Determine base dimensions
    if base_width is None:
        # Default to reasonable overlay size based on original aspect ratio
        if img.width > 2000:
            base_width = 720  # Good for wide overlays
        elif img.width > 1000:
            base_width = 400
        else:
            base_width = img.width
    
    # Calculate base height maintaining aspect ratio
    aspect_ratio = img.height / img.width
    base_height = int(base_width * aspect_ratio)
    
    print(f"\nCreating DPI variants with base size: {base_width}x{base_height}")
    
    # Define scale factors
    scales = {
        "": 1.0,           # Base (100%)
        ".scale-125": 1.25,  # 125%
        ".scale-150": 1.5,   # 150%
        ".scale-200": 2.0    # 200%
    }
    
    # Get output directory (same as input)
    output_dir = os.path.dirname(input_path)
    
    # Create each variant
    for suffix, scale in scales.items():
        target_width = int(base_width * scale)
        target_height = int(base_height * scale)
        
        # Resize image with high quality
        resized = img.resize((target_width, target_height), Image.Resampling.LANCZOS)
        
        # Build output path
        output_file = os.path.join(output_dir, f"{output_name}{suffix}.png")
        
        # Save as PNG with optimization
        resized.save(output_file, "PNG", optimize=True, quality=95)
        
        scale_percent = int(scale * 100)
        print(f"Created {scale_percent}% variant: {output_file} ({target_width}x{target_height})")
    
    print(f"\n✅ Successfully created {len(scales)} DPI variants!")
    print("\nUsage in WPF XAML:")
    print(f'<Image Source="pack://siteoforigin:,,,/Assets/Images/{output_name}.png"/>')
    print("\nWPF will automatically select the appropriate scale based on monitor DPI.")

def main():
    # Configuration
    input_image = r"C:\Users\nicke\Desktop\MetaBloom-AI\MetaBloom.AI.ArenaOverlay\Assets\Images\chatoverlay.png"
    
    # Options - adjust these as needed:
    base_width = 720  # Width for 100% scale (good for ChatOverlay)
    # base_width = 400  # Alternative: smaller size
    # base_width = 220  # Alternative: for coverage overlay width
    
    output_name = "chatoverlay"  # Base name for output files
    
    # Create the variants
    create_dpi_variants(input_image, base_width, output_name)

if __name__ == "__main__":
    main()