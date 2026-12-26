# Sprites

Original art for this gallery, drawn by [`sprites/generate.py`](../../../sprites/generate.py) (Python with Pillow) and
covered by the repository's license. Every cell is 240 × 330 px, so a sheet stays sharp at the 220 px the Frames page
shows it at on a 150% display. To redraw them after changing the script:

```powershell
python samples/PrestoGallery/sprites/generate.py samples/PrestoGallery/PrestoGallery/Assets/Sprites
```

| File | Content |
|---|---|
| `runner.png` | A robot's run cycle: 16 frames in 8 × 2 cells |
| `drone.png` | A hovering drone that bobs and blinks: 12 frames in 6 × 2 cells |
| `pose_000.png` … `pose_007.png` | The robot standing, walking (2), ducking, jumping, falling and cheering (2) |
