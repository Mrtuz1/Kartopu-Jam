# power.blend -> her güç kutusu için ayrı FBX (shape key animasyonlarıyla). .blend değiştirilmez.
# blender --factory-startup -b Assets/_Project/Art/Models/power.blend -P docs/power_blend_fbx.py -- Assets/_Project/Art/Models/Optimized
import bpy, sys, mathutils

out = sys.argv[sys.argv.index("--") + 1]
blend = bpy.data.filepath

# dosyadaki ad -> (oyundaki ad, animasyonun son karesi, taban noktası altta mı)
PARTS = {
    "camur": ("mud", 0, True),
    "dondurma": ("freeze", 0, False),
    "ofke": ("rage", 12, False),
    "portal": ("teleport", 47, False),
    "Turbo": ("turbo", 99, False),
}


def bake_portal(obj):
    # Displace değiştiricisinin nabzı Unity'ye geçmez: iki uç hali shape key olarak pişirilir
    displace = obj.modifiers["Displace"]
    for m in obj.modifiers:
        if m.type == "SUBSURF":
            m.levels = 2

    def evaluated(mid):
        obj.animation_data_clear()
        displace.mid_level = mid
        bpy.context.view_layer.update()
        graph = bpy.context.evaluated_depsgraph_get()
        return bpy.data.meshes.new_from_object(obj.evaluated_get(graph), depsgraph=graph)

    rest = evaluated(0.412)
    full = evaluated(0.23)
    assert len(rest.vertices) == len(full.vertices)
    obj.modifiers.clear()
    obj.data = rest
    obj.shape_key_add(name="Basis", from_mix=False)
    key = obj.shape_key_add(name="nabiz", from_mix=False)
    for i, v in enumerate(full.vertices):
        key.data[i].co = v.co
    for frame, value in ((0, 0.0), (25, 1.0), (47, 0.0)):
        key.value = value
        key.keyframe_insert("value", frame=frame)


for source, (name, end, feet) in PARTS.items():
    bpy.ops.wm.open_mainfile(filepath=blend)
    obj = bpy.data.objects[source]
    for other in list(bpy.data.objects):
        if other != obj:
            bpy.data.objects.remove(other)
    if source == "portal":
        bake_portal(obj)

    # Dönüş ve ölçeği mesh'e işle, ortala, en büyük kenar 1 birim olsun (Unity'deki "size" metre demek)
    bpy.context.view_layer.update()
    me = obj.data
    matrix = obj.matrix_world.copy()
    me.transform(matrix, shape_keys=True)
    obj.matrix_world = mathutils.Matrix.Identity(4)
    basis = [v.co.copy() for v in (me.shape_keys.key_blocks[0].data if me.shape_keys else me.vertices)]
    low = mathutils.Vector([min(p[a] for p in basis) for a in range(3)])
    high = mathutils.Vector([max(p[a] for p in basis) for a in range(3)])
    center = (low + high) / 2
    if feet:
        center.z = low.z
    scale = 1.0 / max(high - low)
    me.transform(mathutils.Matrix.Scale(scale, 4) @ mathutils.Matrix.Translation(-center), shape_keys=True)
    obj.name = me.name = name

    scene = bpy.context.scene
    scene.frame_start, scene.frame_end = 0, max(end, 1)
    scene.frame_set(0)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    path = "%s/power_%s.fbx" % (out, name)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_UNITS", add_leaf_bones=False,
        bake_anim=end > 0, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    print("CIKTI %s boyut=%s shapekey=%s malzeme=%s" % (
        path.split("/")[-1], tuple(round((high - low)[a] * scale, 2) for a in range(3)),
        [k.name for k in me.shape_keys.key_blocks] if me.shape_keys else None,
        [s.material.name for s in obj.material_slots]))
