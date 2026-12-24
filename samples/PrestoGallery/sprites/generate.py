"""Draws the gallery's Frames sprites: a robot's run cycle, a hovering drone and eight robot poses.

    python samples/PrestoGallery/sprites/generate.py samples/PrestoGallery/PrestoGallery/Assets/Sprites

Needs Pillow. A cell is CELL_W x CELL_H pixels, drawn at SS times that size and scaled down.
"""
import math
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

CELL_W, CELL_H, SS = 240, 330, 4
GROUND = 306
SCALE = 0.9

BODY, BODY_HI, BODY_LO = (76, 141, 255), (146, 190, 255), (40, 92, 190)
FAR, FAR_HI, FAR_LO = (38, 80, 160), (58, 108, 200), (24, 52, 110)
AMBER, AMBER_HI, AMBER_LO = (255, 181, 71), (255, 216, 140), (214, 132, 36)
AMBER_FAR, AMBER_FAR_LO = (200, 132, 44), (150, 92, 26)
WHITE, WHITE_HI, WHITE_LO = (226, 233, 245), (255, 255, 255), (160, 174, 200)
WHITE_FAR, WHITE_FAR_LO = (150, 164, 192), (108, 122, 152)
VISOR, VISOR_HI = (14, 22, 38), (36, 52, 84)
JOINT = (24, 38, 70)
AQUA, AQUA_HI = (45, 212, 191), (190, 255, 244)
CORAL, CORAL_HI, CORAL_LO = (255, 107, 122), (255, 168, 176), (196, 60, 84)
STEEL, STEEL_HI, STEEL_LO = (120, 134, 162), (176, 188, 212), (78, 90, 118)


def rad(degrees):
    return degrees * math.pi / 180


def polar(origin, length, angle):
    """A point `length` from `origin`; 0 degrees points down and positive angles swing forward (+x)."""
    return (origin[0] + length * math.sin(rad(angle)), origin[1] + length * math.cos(rad(angle)))


def rotate(point, angle, about=(0, 0)):
    """Rotates clockwise on screen, where y grows downward."""
    c, s = math.cos(rad(angle)), math.sin(rad(angle))
    x, y = point[0] - about[0], point[1] - about[1]
    return (about[0] + x * c - y * s, about[1] + x * s + y * c)


def rounded_rect(center, width, height, radius, angle=0):
    points = []
    hw, hh = width / 2, height / 2
    radius = min(radius, hw, hh)
    for cx, cy, start in ((hw - radius, hh - radius, 0), (-hw + radius, hh - radius, 90),
                          (-hw + radius, -hh + radius, 180), (hw - radius, -hh + radius, 270)):
        for step in range(13):
            a = rad(start + step * 7.5)
            points.append((cx + radius * math.cos(a), cy + radius * math.sin(a)))
    return [(center[0] + x, center[1] + y) for x, y in (rotate(p, angle) for p in points)]


class Cell:
    def __init__(self):
        self.size = (CELL_W * SS, CELL_H * SS)
        self.image = Image.new("RGBA", self.size, (0, 0, 0, 0))

    def _mask(self):
        mask = Image.new("L", self.size, 0)
        return mask, ImageDraw.Draw(mask)

    @staticmethod
    def _draw(draw, shape):
        kind = shape[0]
        if kind == "polygon":
            draw.polygon([(x * SS, y * SS) for x, y in shape[1]], fill=255)
        elif kind == "ellipse":
            (cx, cy), rx, ry = shape[1], shape[2], shape[3]
            draw.ellipse([(cx - rx) * SS, (cy - ry) * SS, (cx + rx) * SS, (cy + ry) * SS], fill=255)
        elif kind == "capsule":
            a, b, r = shape[1], shape[2], shape[3]
            draw.line([(a[0] * SS, a[1] * SS), (b[0] * SS, b[1] * SS)], fill=255, width=int(r * 2 * SS))
            for x, y in (a, b):
                draw.ellipse([(x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS], fill=255)

    def part(self, shapes, base, hi=None, lo=None, bevel=3.0, alpha=255):
        """Fills the shapes with `base`, lit from the top left: a `hi` crescent there and a `lo` one opposite."""
        mask, draw = self._mask()
        for shape in shapes if isinstance(shapes, list) else [shapes]:
            self._draw(draw, shape)
        if alpha != 255:
            mask = mask.point(lambda v: v * alpha // 255)
        self.image.paste(Image.new("RGBA", self.size, base + (255,)), (0, 0), mask)
        offset = int(bevel * SS)
        if lo is not None and offset:
            edge = ImageChops.subtract(mask, ImageChops.offset(mask, -offset, -offset))
            self.image.paste(Image.new("RGBA", self.size, lo + (255,)), (0, 0), edge)
        if hi is not None and offset:
            edge = ImageChops.subtract(mask, ImageChops.offset(mask, offset, offset))
            self.image.paste(Image.new("RGBA", self.size, hi + (255,)), (0, 0), edge.point(lambda v: v * 150 // 255))

    def glow(self, center, rx, ry, color, alpha, blur):
        layer = Image.new("RGBA", self.size, (0, 0, 0, 0))
        draw = ImageDraw.Draw(layer)
        cx, cy = center
        draw.ellipse([(cx - rx) * SS, (cy - ry) * SS, (cx + rx) * SS, (cy + ry) * SS], fill=color + (alpha,))
        self.image.alpha_composite(layer.filter(ImageFilter.GaussianBlur(blur * SS)))

    def finish(self):
        return self.image.resize((CELL_W, CELL_H), Image.LANCZOS)


THIGH, SHIN, SOLE = 40.0, 38.0, 17.5


def boot(ankle, angle):
    return rounded_rect(rotate((ankle[0] + 9, ankle[1] + 7), angle, ankle), 42, 21, 9.5, angle)


def leg_points(hip, thigh, knee, foot):
    knee_at = polar(hip, THIGH, thigh)
    ankle = polar(knee_at, SHIN, thigh - knee)
    return knee_at, ankle, boot(ankle, foot)


def lowest(hip, thigh, knee, foot):
    return max(y for _, y in leg_points(hip, thigh, knee, foot)[2])


def robot(pose):
    """Draws the robot facing right. Angles are degrees; a leg or arm is (upper, bend, end) with the near one first."""
    cell = Cell()
    legs, arms = pose["legs"], pose["arms"]
    lean, tilt = pose.get("lean", 0), pose.get("tilt", 0)
    lift = pose.get("lift", 0)

    hip_offsets = ((3, 0), (-5, -1))
    if "hip" in pose:
        hip = (120, GROUND / SCALE - SOLE - pose["hip"])
    else:
        drop = max(lowest(offset, *leg) for offset, leg in zip(hip_offsets, legs))
        hip = (120, GROUND / SCALE - drop - lift)
    shoulder = polar(hip, -60, -lean)
    head = polar(shoulder, -50, -(lean * 0.4 + tilt))
    head_angle = lean * 0.35 + tilt

    def scaled(shape):
        def s(p):
            return (120 + (p[0] - 120) * SCALE, p[1] * SCALE)
        if shape[0] == "polygon":
            return ("polygon", [s(p) for p in shape[1]])
        if shape[0] == "ellipse":
            return ("ellipse", s(shape[1]), shape[2] * SCALE, shape[3] * SCALE)
        return ("capsule", s(shape[1]), s(shape[2]), shape[3] * SCALE)

    def part(shapes, *colors, **options):
        cell.part([scaled(shape) for shape in (shapes if isinstance(shapes, list) else [shapes])], *colors, **options)

    height = lift + pose.get("air", 0)
    spread = max(0.45, 1 - height / 90)
    cell.glow((120, GROUND + 3), 50 * spread, 7 * spread, (0, 0, 0), int(150 * spread), 3)

    def leg(index, near):
        origin = (hip[0] + hip_offsets[index][0], hip[1] + hip_offsets[index][1])
        knee_at, ankle, sole = leg_points(origin, *legs[index])
        limb = (BODY, BODY_HI, BODY_LO) if near else (FAR, FAR_HI, FAR_LO)
        shoe = (AMBER, AMBER_HI, AMBER_LO) if near else (AMBER_FAR, AMBER_FAR, AMBER_FAR_LO)
        part(("capsule", origin, knee_at, 10.5), *limb)
        part(("capsule", knee_at, ankle, 9.5), *limb)
        part(("ellipse", knee_at, 6, 6), JOINT, bevel=0)
        part(("polygon", sole), *shoe)

    def arm(index, near):
        upper, bend = arms[index][0], arms[index][1]
        origin = (shoulder[0] + (2 if near else -6), shoulder[1] + 12)
        elbow = polar(origin, 31, upper)
        hand = polar(elbow, 29, upper + bend)
        limb = (BODY, BODY_HI, BODY_LO) if near else (FAR, FAR_HI, FAR_LO)
        glove = (WHITE, WHITE_HI, WHITE_LO) if near else (WHITE_FAR, WHITE_FAR, WHITE_FAR_LO)
        part(("capsule", origin, elbow, 8.5), *limb)
        part(("capsule", elbow, hand, 8), *limb)
        part(("ellipse", hand, 11.5, 11.5), *glove)
        if near:
            part(("ellipse", origin, 12, 12), BODY, BODY_HI, BODY_LO, bevel=2)
            part(("ellipse", origin, 5, 5), JOINT, bevel=0)

    arm(1, False)
    leg(1, False)

    torso_center = polar(hip, -30, -lean)
    part(("polygon", rounded_rect(torso_center, 66, 84, 24, lean)), BODY, BODY_HI, BODY_LO, bevel=4)
    part(("polygon", rounded_rect(polar(hip, -6, -lean), 66, 20, 10, lean)), JOINT, bevel=0)
    chest = rotate((torso_center[0] + 12, torso_center[1] - 12), lean, torso_center)
    part(("polygon", rounded_rect(chest, 24, 12, 6, lean)), VISOR, bevel=0)
    part(("polygon", rounded_rect(chest, 14, 5, 2.5, lean)), AQUA, bevel=0)
    part(("capsule", shoulder, polar(shoulder, -10, -lean), 9), JOINT, bevel=0)

    def on_head(x, y):
        return rotate((head[0] + x, head[1] + y), head_angle, head)

    antenna_base = on_head(-8, -42)
    antenna_tip = polar(antenna_base, -26, -(head_angle + pose.get("antenna", 0)))
    part(("capsule", antenna_base, antenna_tip, 2.2), FAR, bevel=0)
    part(("ellipse", antenna_tip, 7.5, 7.5), AMBER, AMBER_HI, AMBER_LO, bevel=2)

    part(("polygon", rounded_rect(head, 110, 90, 36, head_angle)), BODY, BODY_HI, BODY_LO, bevel=4.5)
    part(("ellipse", on_head(-40, 6), 13, 15), AMBER, AMBER_HI, AMBER_LO, bevel=2.5)
    part(("ellipse", on_head(-40, 6), 5, 6), JOINT, bevel=0)
    part(("polygon", rounded_rect(on_head(14, 4), 72, 46, 21, head_angle)), VISOR, None, None)
    part(("polygon", rounded_rect(on_head(4, -11), 36, 5, 2.5, head_angle)), VISOR_HI, bevel=0)

    eyes = pose.get("eyes", "open")
    for x in (8, 34):
        center = on_head(x, 6)
        if eyes == "open":
            part(("polygon", rounded_rect(center, 9.5, 21, 4.75, head_angle)), AQUA, bevel=0)
            part(("ellipse", on_head(x - 1, 0), 2, 3), AQUA_HI, bevel=0)
        elif eyes == "happy":
            left, top, right = on_head(x - 7, 9), on_head(x, 1), on_head(x + 7, 9)
            part([("capsule", left, top, 2.8), ("capsule", top, right, 2.8)], AQUA, bevel=0)
        elif eyes == "focus":
            part(("polygon", rounded_rect(center, 12, 13, 5, head_angle)), AQUA, bevel=0)
            brow = rounded_rect(on_head(x, -3), 16, 8, 2, head_angle + 12)
            part(("polygon", brow), VISOR, bevel=0)
        else:
            part(("polygon", rounded_rect(center, 13, 4.5, 2.25, head_angle)), AQUA, bevel=0)

    leg(0, True)
    arm(0, True)
    return cell.finish()


def smooth(t):
    t = max(0.0, min(1.0, t))
    return math.sin(math.pi * t) ** 2


def ease(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def reach(x, y):
    """The thigh angle and knee bend that put the ankle at (x forward, y below) the hip, knee leading."""
    distance = max(6.0, min(THIGH + SHIN - 0.5, math.hypot(x, y)))
    thigh = math.degrees(math.atan2(x, y) + math.acos((THIGH ** 2 + distance ** 2 - SHIN ** 2) / (2 * THIGH * distance)))
    knee = 180 - math.degrees(math.acos((THIGH ** 2 + SHIN ** 2 - distance ** 2) / (2 * THIGH * SHIN)))
    return thigh, knee


STANCE, FRONT, BACK = 0.4, 24.0, -34.0


def hip_height(phase):
    return 70 + 6 * math.cos(4 * math.pi * (phase - 0.95))


def run_leg(phase):
    """One leg of the run: planted and carried back for the first 40% of the cycle, then swung through with the heel kicked up."""
    phase %= 1
    if phase < STANCE:
        s = phase / STANCE
        push = ease((s - 0.62) / 0.38)
        x, raised = FRONT + (BACK - FRONT) * s, 12 * push
        foot = -10 * (1 - ease(s / 0.14)) + 46 * push
    else:
        s = (phase - STANCE) / (1 - STANCE)
        x = BACK + (FRONT - BACK) * ease(s)
        raised = 12 * (1 - s) + 34 * math.sin(math.pi * s ** 0.75)
        foot = 46 + 22 * smooth(s / 0.7) - 56 * ease((s - 0.35) / 0.65)
    thigh, knee = reach(x, hip_height(phase) - raised)
    return (thigh, knee, foot)


def run_arm(phase):
    swing = math.cos(2 * math.pi * (phase - 0.04))
    return (-(4 + 42 * swing), 84 - 22 * swing)


def run_pose(phase):
    return {
        "legs": (run_leg(phase), run_leg(phase + 0.5)),
        "arms": (run_arm(phase), run_arm(phase + 0.5)),
        "hip": hip_height(phase),
        "air": (hip_height(phase) - 64) * 1.6,
        "lean": 12,
        "tilt": -6 + 2 * math.sin(4 * math.pi * phase),
        "antenna": -16 + 16 * math.sin(4 * math.pi * (phase - 0.12)),
        "eyes": "focus",
    }


UP, OUT = ((112, 34), (-112, -34)), ((98, 26), (-100, -26))

POSES = [
    {"legs": ((7, 5, 0), (-9, 5, 0)), "arms": ((6, 12), (-8, 10)), "antenna": 4},
    {"legs": ((24, 10, -8), (-20, 26, 16)), "arms": ((-26, 30), (24, 26)), "lean": 4, "antenna": -8},
    {"legs": ((-20, 26, 16), (24, 10, -8)), "arms": ((24, 26), (-26, 30)), "lean": 4, "antenna": -12},
    {"legs": ((62, 118, 0), (50, 112, 0)), "arms": ((30, 70), (10, 80)), "lean": 26, "tilt": -14, "antenna": -30, "eyes": "focus"},
    {"legs": ((48, 88, 30), (20, 96, 40)), "arms": UP, "lean": 4, "tilt": -8, "antenna": 22, "lift": 44, "eyes": "happy"},
    {"legs": ((18, 14, 26), (-22, 30, 34)), "arms": OUT, "lean": -4, "tilt": 6, "antenna": 30, "lift": 22},
    {"legs": ((7, 8, 0), (-9, 8, 0)), "arms": OUT, "tilt": -4, "antenna": -10, "eyes": "happy"},
    {"legs": ((14, 30, 20), (-14, 34, 24)), "arms": UP, "tilt": 6, "antenna": 16, "lift": 16, "eyes": "happy"},
]


def drone(t):
    cell = Cell()
    bob = 9 * math.sin(2 * math.pi * t)
    center = (120, 168 + bob)
    spread = 1 - bob / 40
    cell.glow((120, GROUND + 3), 44 * spread, 6.5 * spread, (0, 0, 0), int(140 * spread), 3)

    pulse = 0.5 + 0.5 * math.sin(4 * math.pi * t)
    for x in (-34, 34):
        cell.glow((center[0] + x, center[1] + 76), 9 + 3 * pulse, 16 + 10 * pulse, AQUA, int(150 + 70 * pulse), 5)

    sway = 14 * math.sin(2 * math.pi * (t - 0.18))
    for x in (-34, 34):
        pod = (center[0] + x, center[1] + 50)
        cell.part(("polygon", rounded_rect(pod, 24, 30, 9, x / 6 + sway * 0.3)), STEEL, STEEL_HI, STEEL_LO, bevel=2.5)
        cell.part(("polygon", rounded_rect((pod[0], pod[1] + 14), 16, 6, 3, x / 6 + sway * 0.3)), VISOR, bevel=0)

    mast_top = (center[0], center[1] - 84)
    cell.part(("capsule", (center[0], center[1] - 56), mast_top, 4), STEEL_LO, bevel=0)
    blade = abs(math.cos(math.pi * 3 * t + 0.3))
    cell.part(("ellipse", mast_top, 78, 6), STEEL_HI, alpha=46, bevel=0)
    cell.part(("ellipse", mast_top, 16 + 62 * blade, 5.5), WHITE, WHITE_HI, WHITE_LO, bevel=1.5)
    cell.part(("ellipse", mast_top, 7, 7), AMBER, AMBER_HI, AMBER_LO, bevel=2)

    for x, angle in ((-58, -18), (58, 18)):
        cell.part(("polygon", rounded_rect((center[0] + x, center[1] + 4), 22, 40, 10, angle)), AMBER, AMBER_HI, AMBER_LO, bevel=2.5)

    cell.part(("ellipse", center, 60, 58), CORAL, CORAL_HI, CORAL_LO, bevel=5)
    cell.part(("polygon", rounded_rect((center[0], center[1] + 40), 74, 14, 7)), CORAL_LO, bevel=0)
    visor = (center[0] + 6, center[1] - 4)
    cell.part(("ellipse", visor, 42, 34), VISOR, None, None)
    cell.part(("polygon", rounded_rect((visor[0] - 10, visor[1] - 24), 30, 5, 2.5, -8)), VISOR_HI, bevel=0)

    blink = smooth((t - 0.70) / 0.16)
    look = 5 * math.sin(2 * math.pi * t)
    eye = (visor[0] + 4 + look, visor[1] + 1)
    cell.glow(eye, 20, 20 * (1 - 0.85 * blink), AQUA, 90, 6)
    cell.part(("ellipse", eye, 17, max(2.2, 17 * (1 - 0.88 * blink))), AQUA, bevel=0)
    if blink < 0.4:
        cell.part(("ellipse", (eye[0], eye[1]), 7, 7), VISOR, bevel=0)
        cell.part(("ellipse", (eye[0] - 6, eye[1] - 7), 4, 4), AQUA_HI, bevel=0)
    return cell.finish()


def sheet(frames, columns):
    rows = math.ceil(len(frames) / columns)
    image = Image.new("RGBA", (CELL_W * columns, CELL_H * rows), (0, 0, 0, 0))
    for i, frame in enumerate(frames):
        image.paste(frame, ((i % columns) * CELL_W, (i // columns) * CELL_H))
    return image


def main(folder):
    os.makedirs(folder, exist_ok=True)
    sheet([robot(run_pose(i / 16)) for i in range(16)], 8).save(os.path.join(folder, "runner.png"), optimize=True)
    sheet([drone(i / 12) for i in range(12)], 6).save(os.path.join(folder, "drone.png"), optimize=True)
    for i, pose in enumerate(POSES):
        robot(pose).save(os.path.join(folder, f"pose_{i:03}.png"), optimize=True)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
