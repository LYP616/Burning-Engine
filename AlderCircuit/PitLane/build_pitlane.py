"""Generate the standalone pit lane at the installed Alder track coordinates."""
import math
from pathlib import Path

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

here=Path(__file__).resolve().parent
root=here.parents[1]
destination=root/'Assets'/'Model'/'PitLane'/'SM_Alder_PitLane.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
modules=[]
def group(name,asset=True):
    collection=bpy.data.collections.new(name)
    scene.collection.children.link(collection)
    if asset:
        collection.asset_mark()
        modules.append(collection)
    return collection

def source_object(file,name):
    with bpy.data.libraries.load(str(file)) as (source,target):
        assert name in source.objects
        target.objects=[name]
    return target.objects[0]

roadfile=here.parent/'TrackOnly'/'Alder_Track.blend'
terrainfile=here.parent/'Terrain'/'Alder_Terrain.blend'
road=source_object(roadfile,'Alder_Track_Surface')
terrain=source_object(terrainfile,'SM_Alder_NaturalTerrain')
def bvh(obj):
    return BVHTree.FromPolygons([v.co for v in obj.data.vertices],
                                [list(p.vertices) for p in obj.data.polygons])
ground=bvh(terrain)

def height(x,y):
    p=ground.ray_cast((x,y,70),(0,0,-1),100)[0]
    assert p is not None
    return p.z

# Road inner edge points on the front straight; interpolate the installed shoulder.
edge=sorted((road.data.vertices[i+6].co.copy() for i in range(0,len(road.data.vertices),9)
             if road.data.vertices[i+3].co.y < -103),key=lambda v:v.x)
def road_edge(x):
    for a,b in zip(edge,edge[1:]):
        if a.x<=x<=b.x:
            return a.lerp(b,(x-a.x)/(b.x-a.x))
    raise ValueError(f'No main straight at X={x}')

def material(name,color,roughness=.62,metal=0):
    m=bpy.data.materials.new('M_Pit_'+name)
    m.diffuse_color=(*color,1)
    m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Roughness'].default_value=roughness
    p.inputs['Metallic'].default_value=metal
    return m

paving=material('DarkBroomedConcrete',(.056,.065,.077),.91)
edge_concrete=material('PrecastFooting',(.36,.39,.40),.90)
wall=material('WarmGreyWall',(.60,.62,.60))
stripe=material('WhiteMarking',(.88,.88,.81))
amber=material('SafetyAmber',(.92,.52,.027))
teal=material('PedestrianZone',(.030,.216,.229),.82)
steel=material('Galvanized',(.39,.46,.50),.37,.68)
black=material('PowderCoat',(.024,.034,.046),.46,.38)
roof=material('FoldedMetal',(.14,.19,.25),.43,.45)
glass=material('Glazing',(.027,.108,.153),.24,.31)
blue=material('GarageBlue',(.024,.124,.365),.50)
red=material('StopRed',(.64,.036,.029),.57)

nodes=paving.node_tree.nodes
links=paving.node_tree.links
noise=nodes.new('ShaderNodeTexNoise')
noise.inputs['Scale'].default_value=18
coord=nodes.new('ShaderNodeTexCoord')
links.new(coord.outputs['Object'],noise.inputs['Vector'])
bump=nodes.new('ShaderNodeBump')
bump.inputs['Strength'].default_value=.23
bump.inputs['Distance'].default_value=.025
links.new(noise.outputs['Fac'],bump.inputs['Height'])
links.new(bump.outputs['Normal'],nodes.get('Principled BSDF').inputs['Normal'])

def mesh(name,vertices,faces,material):
    data=bpy.data.meshes.new(name)
    data.from_pydata(vertices,[],faces)
    data.update()
    obj=bpy.data.objects.new(name,data)
    active.objects.link(obj)
    data.materials.append(material)
    return obj

def box(name,x,y,z,dx,dy,dz,material,bevel=0):
    vertices=[(a*dx/2,b*dy/2,c*dz/2) for c in (-1,1)
              for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    obj=mesh(name,vertices,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],material)
    obj.location=(x,y,z)
    if bevel:
        modifier=obj.modifiers.new('Small edge radius','BEVEL')
        modifier.width=bevel
        modifier.segments=2
        obj.modifiers.new('Face normals','WEIGHTED_NORMAL')
    return obj

def beam(name,a,b,width,material):
    a,b=Vector(a),Vector(b)
    center=(a+b)*.5
    obj=box(name,*center,width,width,(b-a).length,material)
    obj.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
    return obj

def text(name,content,x,y,z,size,material,upright=False):
    data=bpy.data.curves.new(name,'FONT')
    data.body=content
    data.size=size
    data.align_x='CENTER'
    data.align_y='CENTER'
    data.extrude=.002
    data.materials.append(material)
    obj=bpy.data.objects.new(name,data)
    active.objects.link(obj)
    obj.location=(x,y,z)
    if upright:
        obj.rotation_euler.x=math.pi/2

xmin,xmax=-44,63
front,back=-78,-55
floor=max(height(x,y) for x in range(xmin,xmax+1,2) for y in range(front,back+1,2))+.13
active=group('01 • Concrete apron')
plate=box('SM_Pit_ConcreteApron',(xmin+xmax)/2,(front+back)/2,(floor+2.65)/2,
          xmax-xmin,back-front,floor-2.65,paving)
plate.data.materials.append(edge_concrete)
for face in plate.data.polygons:
    if face.index!=1:
        face.material_index=1

active=group('02 • Entry ramp')
ramps=[]
def ramp(name,road_x,pad_x):
    sections=36
    offsets=(-4,-3,-1.5,0,1.5,3,4)
    vertices=[]
    peak=0
    for i in range(sections+1):
        t=i/sections
        shift=t*t*(3-2*t)
        for offset in offsets:
            start=road_edge(road_x+offset)
            x=start.x+shift*(pad_x-road_x)
            y=start.y+(front-start.y)*t
            z=start.z+(floor-start.z)*(.74*t+.26*shift)+.31*math.sin(math.pi*t)**2
            if i not in (0,sections):
                z=max(z,height(x,y)+.075)
            vertices.append((x,y,z))
    n=len(offsets)
    top_count=len(vertices)
    vertices.extend((x,y,2.65) for x,y,z in vertices[:])
    faces=[]
    for i in range(sections):
        for j in range(n-1):
            a=i*n+j
            f=(a,a+1,a+n+1,a+n)
            faces.extend((f,tuple(v+top_count for v in reversed(f))))
            x0,y0,z0=vertices[a]
            x1,y1,z1=vertices[a+n]
            peak=max(peak,abs(z1-z0)/math.hypot(x1-x0,y1-y0))
    perimeter=list(range(n))+[i*n+n-1 for i in range(1,sections+1)]
    perimeter+=list(range(sections*n+n-2,sections*n-1,-1))+[i*n for i in range(sections-1,0,-1)]
    for a,b in zip(perimeter,perimeter[1:]+perimeter[:1]):
        faces.append((a,a+top_count,b+top_count,b))
    obj=mesh(name,vertices,faces,paving)
    obj.data.materials.append(edge_concrete)
    for poly in list(obj.data.polygons)[-len(perimeter):]:
        poly.material_index=1
    assert peak<.25,(name,peak)
    surface=BVHTree.FromPolygons([Vector(v) for v in vertices[:top_count]],
        [(i*n+j,i*n+j+1,(i+1)*n+j+1,(i+1)*n+j)
         for i in range(sections) for j in range(n-1)])
    for i in range(sections):
        for j in range(n-1):
            for a,b in ((.25,.25),(.5,.5),(.75,.75)):
                p0=Vector(vertices[i*n+j]).lerp(Vector(vertices[i*n+j+1]),a)
                p1=Vector(vertices[(i+1)*n+j]).lerp(Vector(vertices[(i+1)*n+j+1]),a)
                p=p0.lerp(p1,b)
                hit=surface.ray_cast((p.x,p.y,30),(0,0,-1),40)[0]
                assert hit is not None and hit.z>height(p.x,p.y)-.009,(name,i,j,p,hit)
    print(name,'peak rise/run',round(peak,3))
    ramps.append((vertices,n,sections))

ramp('SM_Pit_EntryRamp',-66,-37)
active=group('10 • Exit ramp')
ramp('SM_Pit_ExitRamp',76,54)

active=group('03 • Garage bays')
garage_x=-37
garage_y=-52.9
garage_front=-57.5
for i in range(5):
    x=garage_x+i*6
    box('Garage bay rear wall',x,-48.1,floor+2.14,5.98,.26,4.28,wall,.04)
    box('Bay back smoke glazing',x,-48.24,floor+2.82,3.1,.09,.83,glass,.04)
    box('Service workbench',x,-49.15,floor+.49,3,.64,.98,black,.045)
    box('Workbench top',x,-49.13,floor+1.0,3.11,.72,.08,steel,.025)
    box('Tool chest',x+1.6,-49.49,floor+.50,.62,.46,1.0,red,.033)
    box('Interior light',x,garage_y,floor+3.85,2.8,.15,.11,stripe,.025)
    box('Rolling door cassette',x,garage_front,floor+3.8,5.52,.29,.52,black,.028)
    for k in range(4):
        box('Retracted shutter slat',x,garage_front-.18,floor+3.66+k*.074,5.33,.051,.05,steel,.007)
    box('Bay number panel',x,garage_front-.29,floor+4.34,1.43,.07,.52,blue,.035)
    text('Garage number',f'{i+1:02}',x,garage_front-.335,floor+4.34,.38,stripe,True)
    box('Threshold slot drain',x,garage_front-.56,floor+.014,5.24,.27,.025,black)
    for k in range(24):
        box('Drain grating',x-2.50+k*.216,garage_front-.56,floor+.031,.021,.271,.013,steel)
for x in [garage_x-3+i*6 for i in range(6)]:
    box('Workshop dividing wall',x,garage_y+.45,floor+1.98,.22,8.0,3.96,wall,.027)
    box('Garage column plinth',x,garage_front-.045,floor+.37,.45,.45,.74,edge_concrete,.04)
    box('Garage portal column',x,garage_front,floor+2.11,.30,.31,4.22,steel,.033)
box('Standing-seam roof',garage_x+12,garage_y,floor+4.42,30.7,10.35,.29,roof,.055)
box('Garage fascia',garage_x+12,garage_front-.22,floor+4.37,30.5,.31,.81,blue,.04)
for x in [garage_x-2.8+i*.88 for i in range(35)]:
    box('Standing seam',x,garage_y,floor+4.58,.047,10.22,.034,steel,.005)

paddockfile=here.parent/'HeroAssets'/'Paddock_Reference.blend'
def place_shelter(prefix,name,x,y):
    global active
    active=group(name)
    with bpy.data.libraries.load(str(paddockfile)) as (source,target):
        target.collections=[next(key for key in source.collections if key.startswith(prefix))]
    source=target.collections[0]
    objs=list(source.objects)
    extent=[obj.matrix_basis @ Vector(corner) for obj in objs for corner in obj.bound_box]
    center=[(min(p[i] for p in extent)+max(p[i] for p in extent))/2 for i in (0,1)]
    translate=Matrix.Translation((x-center[0],y-center[1],floor))
    for obj in objs:
        active.objects.link(obj)
        obj.location+=translate.translation
    bpy.data.collections.remove(source)
place_shelter('07','04 • Blue steel canopy',-3,-52.7)
place_shelter('08','05 • White tent A',7,-52.7)
place_shelter('09','06 • White tent B',12,-52.7)

active=group('07 • Crew work area')
box('Pedestrian zone',19.3,-55,floor+.009,6.2,13.8,.016,teal)
for x in (16.19,22.41):
    box('Staff lane edge',x,-55,floor+.018,.14,13.8,.02,stripe)
text('Ground sign Crew','CREW',19.3,-61,floor+.026,.78,stripe)
for i in range(4):
    x=17.10+i*1.46
    box('Crew bollard base',x,-59,floor+.08,.38,.38,.16,edge_concrete,.04)
    box('Crew guard bollard',x,-59,floor+.48,.12,.12,.86,amber,.027)
    box('Bollard black collar',x,-59,floor+.66,.123,.123,.15,black)
box('Crew tool island',19.3,-51.6,floor+.55,3.5,.72,1.1,black,.055)
box('Crew work surface',19.3,-51.6,floor+1.11,3.58,.83,.10,steel,.035)

active=group('08 • Parking and pit markings')
def mark(name,x,y,w,h,mat=stripe):
    box(name,x,y,floor+.016,w,h,.025,mat)
for i in range(7):
    x=26.5+i*4.57
    mark('Temporary parking divider',x,-52.0,.12,7.2)
    if i<6:
        text('Temporary space number',f'P{i+1}',x+2.29,-55.3,floor+.033,.61,stripe)
mark('Temporary parking rear',40.2,-48.4,27.42,.13)
for i in range(4):
    x=30.2+i*9.1
    mark('Transport bay separator',x,-65.5,.13,14.4,amber)
    if i<3:
        text('Transport bay number',f'T{i+1}',x+4.55,-61.8,floor+.033,.83,amber)
mark('Transport bay stop line',43.85,-58.3,27.31,.13,amber)
for x in range(-41,57,5):
    mark('Pit traffic dashed divider',x,-76,2.8,.12,amber)
for i in range(5):
    x=garage_x+i*6
    mark('Service zone left',x-2.7,-61,.11,5.7)
    mark('Service zone right',x+2.7,-61,.11,5.7)
    mark('Service loading limit',x,-63.87,5.5,.14)
for i in range(7):
    mark('Crew crosswalk',16.8+i*.76,-67,.39,3.15)
text('Entry pavement lettering','PIT IN',-37,-79,floor+.034,.98,stripe)
text('Exit pavement lettering','PIT OUT',54,-79,floor+.034,.98,stripe)
for x,w in [(-43,1.5),(8,81),(61,4)]:
    mark('Front apron separation',x,-80.3,w,.14,stripe)
# Mark ramp edges on each ramp's actual generated surface.
for vertices,n,sections in ramps:
    for column in (0,n-2):
        line=[]
        for i in range(sections+1):
            a,b=(Vector(v) for v in vertices[i*n+column:i*n+column+2])
            for fraction in ((.18,.28) if column==0 else (.72,.82)):
                line.append(a.lerp(b,fraction)+Vector((0,0,.016)))
        mesh('Ramp edge stripe',line,[(2*i,2*i+1,2*i+3,2*i+2) for i in range(sections)],stripe)

active=group('09 • Pit separation fence')
def fence(x0,x1,y):
    count=math.ceil((x1-x0)/2.5)
    for i in range(count+1):
        x=x0+(x1-x0)*i/count
        box('Fence anchor block',x,y,floor+.12,.43,.44,.24,edge_concrete,.043)
        box('Fence main post',x,y,floor+1.05,.085,.10,1.94,black)
    for z in (.35,1.93):
        beam('Fence horizontal frame',(x0,y,floor+z),(x1,y,floor+z),.06,black)
    # Regular low-cost open wire grid, with real thickness.
    for i in range(1,8):
        beam('Fence grid horizontal',(x0,y,floor+.35+i*.176),
             (x1,y,floor+.35+i*.176),.012,black)
    for i in range(1,math.ceil((x1-x0)/.20)):
        x=x0+i*.20
        beam('Fence grid vertical',(x,y,floor+.35),(x,y,floor+1.93),.012,black)
fence(-32,9,front+.25)
fence(12.7,48.65,front+.25)
for x in (-41.55,-32.45,49.45,58.55):
    box('Vehicle access pedestal',x,front-.10,floor+.52,.31,.31,1.04,edge_concrete,.04)
    box('Vehicle access reflector',x,front-.26,floor+.72,.16,.035,.12,amber,.017)

# Move whole structures to the shortened platform. Parking markings use the adjusted footprint.
for collection in modules:
    kind=collection.name[:2]
    if kind in ('03','04','05','06','07'):
        for obj in collection.objects:
            obj.location.y-=8
    if kind=='08':
        scale=(back-front)/34
        transform=Matrix.Translation((0,front+81*scale,0)) @ Matrix.Diagonal((1,scale,1,1))
        bpy.context.view_layer.update()
        for obj in collection.objects:
            if not obj.name.startswith('Ramp edge stripe'):
                if obj.type=='FONT':
                    obj.location.y=front+(obj.location.y+81)*scale
                else:
                    obj.matrix_world=transform @ obj.matrix_world

# Consolidate each asset into a compact mesh and keep separately placeable children.
for collection in modules:
    bpy.ops.object.select_all(action='DESELECT')
    pieces=list(collection.objects)
    graph=bpy.context.evaluated_depsgraph_get()
    for source in pieces:
        evaluated=source.evaluated_get(graph)
        data=bpy.data.meshes.new_from_object(evaluated,preserve_all_data_layers=True,depsgraph=graph)
        obj=bpy.data.objects.new('Consolidated part',data)
        collection.objects.link(obj)
        obj.matrix_world=source.matrix_world
        obj.select_set(True)
    for source in pieces:
        bpy.data.objects.remove(source,do_unlink=True)
    bpy.context.view_layer.objects.active=next(o for o in collection.objects if o.select_get())
    if len(pieces)>1:
        bpy.ops.object.join()
    obj=bpy.context.object
    old_world=obj.matrix_world.copy()
    coords=[old_world @ v.co for v in obj.data.vertices]
    origin=Vector(((min(v.x for v in coords)+max(v.x for v in coords))/2,
                   (min(v.y for v in coords)+max(v.y for v in coords))/2,floor))
    obj.data.transform(Matrix.Translation(-origin) @ old_world)
    obj.matrix_world=Matrix.Translation(origin)
    obj.name=obj.data.name='SM_Pit_'+''.join(word.capitalize() for word in collection.name.split(' • ')[1].split())
    assert not obj.data.validate(),obj.name
bpy.ops.object.select_all(action='DESELECT')
for collection in modules:
    next(iter(collection.objects)).select_set(True)
bpy.ops.export_scene.fbx(filepath=str(destination),use_selection=True,object_types={'MESH'},
    apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
    use_triangles=True,add_leaf_bones=False,bake_anim=False)
bpy.ops.object.select_all(action='DESELECT')

def camera(name,target,offset,scale):
    data=bpy.data.cameras.new(name)
    obj=bpy.data.objects.new(name,data)
    scene.collection.objects.link(obj)
    target=Vector(target)
    obj.location=target+Vector(offset)
    obj.rotation_euler=(target-obj.location).to_track_quat('-Z','Y').to_euler()
    data.type='ORTHO'
    data.ortho_scale=scale
    return obj
scene.camera=camera('Pit lane overview',(6,-72,7),(-12,-102,88),170)
world=bpy.data.worlds.new('Soft blue studio')
world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.22,.29,.40,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.67
scene.world=world
sun_data=bpy.data.lights.new('Sun','SUN')
sun_data.energy=3.1
sun_data.angle=.09
sun=bpy.data.objects.new('Sun',sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler=(.59,-.63,-.38)
scene.render.engine='CYCLES'
scene.cycles.samples=24
scene.cycles.use_denoising=True
scene.render.resolution_x=1800
scene.render.resolution_y=1030
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.shading.color_type='MATERIAL'
            area.spaces.active.overlay.show_overlays=False
            area.spaces.active.region_3d.view_perspective='CAMERA'
bpy.context.preferences.filepaths.save_version=0
scene.render.filepath='//PitLane_Overview.png'
bpy.ops.wm.save_as_mainfile(filepath=str(here/'Alder_PitLane.blend'),compress=True)
print(f'Aperture deck elevation {floor:.3f} m; ten reusable modules',flush=True)
bpy.ops.render.render(write_still=True)
scene.collection.objects.link(road)
scene.collection.objects.link(terrain)
road.hide_render=False
terrain.hide_render=False
scene.render.filepath='//PitLane_Alignment.png'
bpy.ops.render.render(write_still=True)
