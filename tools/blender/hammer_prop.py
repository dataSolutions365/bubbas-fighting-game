import bpy,sys,mathutils
glb,prop=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
h=bpy.data.objects['Hammer_Double']
bpy.context.view_layer.update()
mw=h.matrix_world.copy(); h.parent=None; h.matrix_world=mathutils.Matrix.Identity(4); h.data.transform(mw)
for o in list(bpy.data.objects):
    if o.type=='EMPTY': bpy.data.objects.remove(o)
zs=[v.co.z for v in h.data.vertices]; s=1.15/(max(zs)-min(zs)); mid=(max(zs)+min(zs))/2
h.data.transform(mathutils.Matrix.Scale(s,4)@mathutils.Matrix.Translation((0,0,-mid))); h.name='HammerProp'
bpy.context.view_layer.update(); print("PROPDIM",h.dimensions[:], h.scale[:])
bpy.ops.export_scene.fbx(filepath=prop, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y')
