# Assets Directory Structure

## Overview
This directory contains all visual assets for the MetaBloom AI Arena Overlay application.

## Directory Structure

### Images/

#### Backgrounds/
Place background images/textures here:
- `score_pod_normal.png` - Default score pod background
- `score_pod_recommended.png` - Highlighted/recommended card background
- `score_pod_hover.png` - Hover state background
- `chat_overlay_bg.png` - ChatOverlay background texture

#### Borders/
Place border/frame images here:
- `score_pod_border.png` - Score pod border/frame
- `score_pod_border_recommended.png` - Recommended card border (golden glow)
- `chat_overlay_frame.png` - Premium chat overlay border

#### Icons/
Place icon images here:
- `score_icon.png` - Icon for score display (replaces "S:")
- `winrate_icon.png` - Icon for win rate display (replaces "W:")
- `ai_assistant.png` - AI assistant avatar/icon
- `recommended_star.png` - Star or indicator for recommended cards

#### Effects/
Place effect images/animations here:
- `glow_effect.png` - Glow effect for recommended cards
- `particle_effect.png` - Particle effects for special cards
- `shimmer_animation.gif` - Shimmer/shine animation

#### ScoreOverlay/
Score overlay specific assets:
- `left_pod_bg.png` - Left score pod specific background
- `center_pod_bg.png` - Center score pod specific background
- `right_pod_bg.png` - Right score pod specific background

#### ChatOverlay/
Chat overlay specific assets:
- `message_bubble.png` - Message bubble background
- `typing_indicator.gif` - Animated typing indicator
- `header_decoration.png` - Header decoration element

### Fonts/
Place custom font files here:
- `MetaBloom-Bold.ttf` - Bold font for headers
- `MetaBloom-Regular.ttf` - Regular font for body text
- `MetaBloom-Light.ttf` - Light font for secondary text

## Asset Specifications

### Recommended Image Formats
- **PNG**: For images requiring transparency
- **JPG**: For backgrounds without transparency
- **GIF**: For simple animations
- **SVG**: For scalable vector graphics (if supported)

### Recommended Sizes
- **Score Pod Backgrounds**: 100x50 pixels (or larger for high DPI)
- **Chat Overlay Background**: 720x100 pixels minimum
- **Icons**: 24x24 or 32x32 pixels
- **Effects**: Variable based on design

### Naming Convention
- Use lowercase with underscores: `score_pod_normal.png`
- Include state in name: `_hover`, `_active`, `_disabled`
- Include size if multiple versions: `icon_24.png`, `icon_32.png`

## Notes for Design Team

1. **Transparency**: Use PNG format for any images requiring transparency
2. **High DPI**: Consider providing 2x versions for high DPI displays (suffix with `@2x`)
3. **Color Modes**: If supporting multiple themes, prefix with theme name: `dark_score_pod.png`, `light_score_pod.png`
4. **Optimization**: Optimize images for web/application use to reduce file size

## Integration Status

- [ ] Score Pod Backgrounds
- [ ] Score Pod Borders
- [ ] Score/Win Rate Icons
- [ ] Chat Overlay Background
- [ ] Chat Overlay Border
- [ ] AI Assistant Icon
- [ ] Glow Effects
- [ ] Custom Fonts

## Contact
For questions about asset specifications or integration, please refer to the development team.