# Globe

| File | Content |
|---|---|
| `land.png` | The world's land, white on black: 720 × 360 at 1 bit, equirectangular, from longitude -180 and latitude 90 at the top left |

Made from the 1:50m land polygons of [Natural Earth](https://www.naturalearthdata.com/) 5.1.2, which are in the
[public domain](https://www.naturalearthdata.com/about/terms-of-use/), by [`globe/generate.py`](../../../globe/generate.py)
(Python with Pillow). To make it again, download
[`ne_50m_land.geojson`](https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/ne_50m_land.geojson)
to a folder outside the repository and run:

```powershell
python -I samples/PrestoGallery/globe/generate.py <folder>/ne_50m_land.geojson samples/PrestoGallery/PrestoGallery/Assets/Globe/land.png
```
