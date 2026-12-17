# kedi.blend'e can-can dansı ekler, önizleme karelerini çizer ve istenirse FBX çıkarır. .blend kaydedilmez.
# blender --factory-startup -b Assets/_Project/Art/Models/Optimized/kedi.blend -P docs/kedi_dans.py -- <onizleme_klasoru> Assets/_Project/Art/Models/Optimized/kedi_dans.fbx
import bpy, sys, math
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
preview = args[0]
fbx = args[1] if len(args) > 1 else None

arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
scene = bpy.context.scene

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
FRONT = -1  # yüzün baktığı yön (Y ekseninde); önizlemeyle doğrulanır


def rot(*turns):
    """Armature eksenlerinde (derece) sırayla dönüş."""
    r = Matrix.Identity(3)
    for axis, deg in turns:
        r = Matrix.Rotation(math.radians(deg), 3, axis) @ r
    return r


def pose(name, frame, turn=None, move=None):
    bone = arm.pose.bones[name]
    rest = arm.data.bones[name].matrix_local.to_3x3()
    bone.rotation_mode = "QUATERNION"
    bone.rotation_quaternion = (rest.inverted() @ (turn if turn else Matrix.Identity(3)) @ rest).to_quaternion()
    bone.location = rest.inverted() @ (move if move else Vector((0, 0, 0)))
    bone.keyframe_insert("rotation_quaternion", frame=frame)
    bone.keyframe_insert("location", frame=frame)


BEAT = 8          # bir vuruş (kare, 24 fps)
BEATS = 8         # döngü


def key(frame, leg_r=0, leg_l=0, arm_r=0, arm_l=0, arm_fr=0, arm_fl=0, head=0, sway=0, lean=0, bob=0.0, twist=0):
    """leg: bacağı öne savurma; arm: kolu yana kaldırma; arm_f: kolu öne; head: baş yana eğik;
    sway: kalça yana; lean: gövde geri; bob: gövde yukarı; twist: gövde dikey eksende."""
    lift = Z * bob
    pose("kafa", frame, rot((Y, head), (Z, twist * 0.5), (X, FRONT * lean * 0.4)), lift)
    pose("vucut", frame, rot((X, FRONT * lean), (Y, sway), (Z, twist)), lift)
    for side, sign, leg, up, fwd in (("r", 1, leg_r, arm_r, arm_fr), ("l", -1, leg_l, arm_l, arm_fl)):
        pose("pelvis." + side, frame)
        # öne savurma: aşağı bakan bacak yüzün baktığı yöne döner
        pose("foot." + side, frame, rot((X, FRONT * leg), (Z, sign * max(leg, 0) * 0.34)))
        pose("hand." + side, frame, rot((Y, -sign * up), (Z, sign * FRONT * fwd)))


for o in (arm,):
    o.animation_data_clear()
for bone in arm.pose.bones:
    bone.matrix_basis = Matrix.Identity(4)
arm.animation_data_create()
arm.animation_data.action = bpy.data.actions.new("dance")

# Can-can: çift vuruşta sağ, tek vuruşta sol tekme; arada dizler kırılıp zıplamaya hazırlanır
for beat in range(BEATS):
    f = beat * BEAT
    right = beat % 2 == 0
    finale = beat >= 6  # son iki vuruş: iki kol havada
    up = 95 if finale else 62
    key(f, leg_r=-8, leg_l=-8, arm_r=12, arm_l=12, head=0, sway=0, lean=-4, bob=-0.28)          # çök
    kick = dict(leg_r=112) if right else dict(leg_l=112)
    key(f + 3, **kick,
        arm_r=up if (right or finale) else 30, arm_l=up if (not right or finale) else 30,
        arm_fr=10, arm_fl=10, head=13 if right else -13, sway=-9 if right else 9,
        lean=13, bob=0.55, twist=10 if right else -10)                                              # tekme
    kick = dict(leg_r=90) if right else dict(leg_l=90)
    key(f + 5, **kick,
        arm_r=up - 14 if (right or finale) else 24, arm_l=up - 14 if (not right or finale) else 24,
        head=10 if right else -10, sway=-7 if right else 7, lean=9, bob=0.38, twist=7 if right else -7)  # havada
key(BEATS * BEAT, leg_r=-8, leg_l=-8, arm_r=12, arm_l=12, lean=-4, bob=-0.28)

scene.frame_start, scene.frame_end = 0, BEATS * BEAT
scene.render.fps = 24

# ---- önizleme ----
camera = bpy.data.objects.new("onizleme", bpy.data.cameras.new("onizleme"))
scene.collection.objects.link(camera)
camera.data.type = "ORTHO"
camera.data.ortho_scale = 9.5
scene.camera = camera
for o in bpy.data.objects:
    if o.type in ("LIGHT", "CAMERA") and o != camera:
        o.hide_render = True
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "TEXTURE"
scene.render.resolution_x = scene.render.resolution_y = 360
scene.render.film_transparent = False


def shot(name, frame, yaw):
    scene.frame_set(frame)
    d = Vector((math.sin(math.radians(yaw)), FRONT * math.cos(math.radians(yaw)), 0.12)).normalized()
    center = Vector((0, 0, -2.2))
    camera.location = center + d * 30
    camera.rotation_euler = (center - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = "%s/%s.png" % (preview, name)
    bpy.ops.render.render(write_still=True)


for i, frame in enumerate((0, 3, 5, 11, 13, 51, 59)):
    shot("on_%d" % i, frame, 0)
    shot("yan_%d" % i, frame, 65)

if fbx:
    scene.frame_set(0)
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    arm.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm
    for a in list(bpy.data.actions):
        if a.name != "dance":
            bpy.data.actions.remove(a)
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_UNITS", add_leaf_bones=False,
        bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    print("FBX", fbx)
print("BITTI")
