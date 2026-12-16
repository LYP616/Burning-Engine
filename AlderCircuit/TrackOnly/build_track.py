"""Build the isolated road model and export its Unity meshes."""
import bisect
import math
from pathlib import Path
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import interpolate_bezier, intersect_line_line_2d

folder = Path(__file__).resolve().parent
unity = folder.parents[1] / 'Assets' / 'Model' / 'AlderTrackOnly'
# Centerline traced from the full-circuit view, starting on the front straight.
trace = [
    (660,925),(850,925),(1040,925),(1150,925),(1240,918),(1314,895),(1360,850),
    (1381,781),(1383,700),(1370,615),(1384,546),(1421,480),(1485,408),
    (1501,366),(1486,324),(1432,283),(1340,246),(1249,210),(1190,167),
    (1164,119),(1110,83),(1040,67),(875,64),(688,66),(532,73),(470,75),(416.95,77.42),
    (368.83,88.87),(332.03,120.17),(316.39,162.92),(326.45,205.67),
    (359.92,236.96),(407.84,248.42),(458,247),(510,244),
    (586,233),(647,211),(704,198),(754,203),(817,230),(876,251),
    (968,261),(1039,277),(1086,306),(1102,353),(1093,407),(1065,464),
    (1029,524),(979,552),(922,563),(858,554),(796,520),(726,458),
    (664,413),(593,394),(526,394),(437,409),(333,427),(231,431),
    (149,447),(81,476),(39,523),(31,575),(46,662),(64,777),(88,866),
    (129,917),(194,930),(290,925),(435,925),(550,925)
]
width, shoulder, thickness = 42.0, .85, .34
edge = width/2 + shoulder
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'

def height(x, y):
    hill = 3.4 * math.exp(-((x+55)/56)**2 - ((y-30)/62)**2)
    elevation = 4 + .071*(y+110) + hill + 1.20*math.sin(x/42)*math.sin((y+110)/49)
    # Ease the grades through the three tightest curves so the widened inner lanes stay drivable.
    for cx, cy, level in ((-112,94,20.10),(166,44,15.0),(72,51,15.32)):
        distance = math.hypot(x-cx,y-cy)
        blend = min(1.0,max(0.0,(distance-8)/30))
        blend = blend*blend*(3-2*blend)
        elevation = level + (elevation-level)*blend
    return elevation

def smoothstep(a, b, value):
    t = min(1., max(0., (value-a)/(b-a)))
    return t**3 * (t*(t*6-15)+10)


controls = []
# Replace the pinched continuation at the western hairpin with room for a
# 32 m centreline radius, following the original direction of travel.
west_hairpin = [(-58,128),(-75,133),(-89,134)]
west_hairpin += [(-89-32*math.sin(a),102+32*math.cos(a))
                 for a in (math.pi*i/8 for i in range(1,8))]
west_hairpin += [(-89,70),(-75,70.5),(-62,73)]
for i,(u,v) in enumerate(trace):
    depth = (925-v)/860
    x = (u-780)*.213*(1+.14*depth)
    y = (925-v)*.269-110
    if 23 <= i <= 35:
        x,y = west_hairpin[i-23]
    # Keep space between the parallel straights on either side of the infield.
    y += 13 * smoothstep(105, 123, y) * smoothstep(-76, -38, x) * (1-smoothstep(18, 93, x))
    y -= 11 * smoothstep(8, 26, y) * (1-smoothstep(37, 50, y)) * smoothstep(-137, -89, x) * (1-smoothstep(-42, 14, x))
    # Add the extra width away from the pit lane on the start/finish straight.
    # Blend the shift out toward the adjoining bends without a tangent break.
    shift = 5 * (1-smoothstep(70, 123, abs(x))) * (1-smoothstep(-107, -79, y))
    controls.append(Vector((x, y-shift, height(x,y))))
def periodic_curve(points):
    # C2-continuous spans with evenly spaced control points on the final pass.
    spans = []
    for i, p in enumerate(points):
        prev, after = points[i-1], points[(i+1)%len(points)]
        spans.append(((prev+4*p+after)/6, (2*p+after)/3, (prev+2*p)/3))
    samples = []
    for i, (p, right, _) in enumerate(spans):
        end, _, left = spans[(i+1)%len(spans)]
        samples.extend(interpolate_bezier(p, right, left, end, 48)[:-1])
    samples.append(samples[0])
    distances = [0.]
    for a,b in zip(samples,samples[1:]):
        distances.append(distances[-1]+(b-a).length)
    return spans,samples,distances

def position_at(samples, distances, distance):
    distance %= distances[-1]
    i = bisect.bisect_right(distances,distance)-1
    return samples[i].lerp(samples[i+1],(distance-distances[i])/(distances[i+1]-distances[i]))

_,guide,guide_distances = periodic_curve(controls)
guide_count = round(guide_distances[-1]/3)
evenly_spaced = [position_at(guide,guide_distances,i*guide_distances[-1]/guide_count)
                 for i in range(guide_count)]
# An arc-length filter rounds curvature peaks without moving the long straights.
weights = [math.exp(-.5*(i/3.35)**2) for i in range(-10,11)]
weight_sum = sum(weights)
smooth_controls = [
    sum((evenly_spaced[(i+k)%guide_count]*w for k,w in zip(range(-10,11),weights)),
        Vector((0,0,0)))/weight_sum for i in range(guide_count)
]
# Round the two hairpins and the central S-bend separately. A local arc-length
# filter keeps the start straight and the rest of the circuit in their places.
for x, y, sigma, plateau, reach in ((164,41,9.2,28,92), (-120,102,4.7,32,84),
                                    (72,51,7.8,19,70), (42,-7,6.5,15,48)):
    apex = min(range(guide_count), key=lambda i: (evenly_spaced[i].xy - Vector((x,y))).length_squared)
    offsets = range(-math.ceil(3.3*sigma), math.ceil(3.3*sigma)+1)
    weights = [math.exp(-.5*(offset/sigma)**2) for offset in offsets]
    total = sum(weights)
    for i, control in enumerate(smooth_controls):
        distance = min(abs(i-apex), guide_count-abs(i-apex)) * guide_distances[-1]/guide_count
        blend = 1-smoothstep(plateau, reach, distance)
        if blend > 0:
            relaxed = sum((evenly_spaced[(i+k)%guide_count]*w for k,w in zip(offsets,weights)),
                          Vector((0,0,0)))/total
            smooth_controls[i] = control.lerp(relaxed, blend)

bezier,dense,arc = periodic_curve(smooth_controls)
lap = arc[-1]
count = math.ceil(lap/.45)
step = lap/count

def sample(distance):
    return position_at(dense,arc,distance)

# Metres from the origin of the survey. Keep the original centreline so the
# gates, AI, bridges and pit frontage stay put. Ease each end over the entire
# approach to avoid a sudden change of grade on the inside of the bend.
banked_turns = [
    (350, 402, 432, 490, 11.0),   # sweep onto the back straight
    (968, 1064, 1094, 1190, 10.5) # downhill bend on the west side
]

def camber(distance, turn):
    natural = -.027*math.tanh(turn*1.8)
    for start, entry, exit, end, degrees in banked_turns:
        if start < distance < end:
            t = min((distance-start)/(entry-start), 1., (end-distance)/(end-exit))
            return natural + (-math.tan(math.radians(degrees))-natural)*t*t*(3-2*t)
    return natural

frames = []
for i in range(count):
    distance = i*step
    p = sample(distance)
    f = (sample(distance+.3)-sample(distance-.3)).xy.normalized()
    prev = (p-sample(distance-9)).xy.normalized()
    after = (sample(distance+9)-p).xy.normalized()
    bank = camber(distance, prev.cross(after))
    frames.append((p,Vector((-f.y,f.x)),bank))

def position(i, offset, z=0):
    p,n,bank = frames[i%count]
    return (p.x+n.x*offset, p.y+n.y*offset, p.z+offset*bank+z)

def collection(name):
    c = bpy.data.collections.new(name)
    scene.collection.children.link(c)
    return c

render_group = collection('01 Road')
collision_group = collection('02 Unity collision')
guides = collection('03 Centerline and installation guides')
presentation = collection('04 Cameras and lighting')

def mesh(name, group, verts, faces):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    data.update()
    obj = bpy.data.objects.new(name,data)
    group.objects.link(obj)
    return obj

def shader(name, color, roughness):
    material = bpy.data.materials.new(name)
    material.diffuse_color = (*color,1)
    material.use_nodes = True
    bs = material.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value = (*color,1)
    bs.inputs['Roughness'].default_value = roughness
    return material,bs

# Periodic albedo with aggregate and directional rubber wear. U is lateral, V repeats along the lap.
size = 512
rng = np.random.default_rng(208)
yy,xx = np.mgrid[0:size,0:size]/size
grain = rng.normal(0,.0048,(size,size))
variation = sum(a*np.sin(2*np.pi*(u*xx+v*yy)+p) for a,u,v,p in [
    (.0038,3,1,.5),(.0028,8,2,.3),(.0018,21,5,1.2),(.0011,59,29,2)])
wear = np.exp(-((xx-.39-.018*np.sin(yy*math.tau))/.07)**2)
wear += np.exp(-((xx-.61-.014*np.cos(yy*math.tau))/.075)**2)
gray = np.clip(.079+grain+variation-.012*wear,.035,.14)
rgba = np.stack((gray*.97,gray,gray*1.04,np.ones_like(gray)),axis=-1)
# Explicit linear to sRGB encoding for the portable PNG.
rgb = np.where(rgba[:,:,:3]<=.0031308,12.92*rgba[:,:,:3],1.055*rgba[:,:,:3]**(1/2.4)-.055)
png = bpy.data.images.new('Export albedo',width=size,height=size,alpha=False)
png.pixels.foreach_set(np.concatenate([rgb,rgba[:,:,3:]],axis=2).astype(np.float32).ravel())
png.filepath_raw=str(unity/'Alder_Asphalt.png')
png.file_format='PNG'
png.save()
bpy.data.images.remove(png)
tex=bpy.data.images.load(str(unity/'Alder_Asphalt.png'))
tex.pack()

asphalt,bs=shader('Alder Asphalt',(.078,.08,.084),.87)
nodes=asphalt.node_tree.nodes
links=asphalt.node_tree.links
image=nodes.new('ShaderNodeTexImage')
image.image=tex
links.new(image.outputs['Color'],bs.inputs['Base Color'])
noise=nodes.new('ShaderNodeTexNoise')
noise.inputs['Scale'].default_value=65
coord=nodes.new('ShaderNodeTexCoord')
links.new(coord.outputs['Object'],noise.inputs['Vector'])
bump=nodes.new('ShaderNodeBump')
bump.inputs['Strength'].default_value=.22
bump.inputs['Distance'].default_value=.013
links.new(noise.outputs['Fac'],bump.inputs['Height'])
links.new(bump.outputs['Normal'],bs.inputs['Normal'])
verge,_=shader('Alder Paved Shoulder',(.096,.099,.104),.90)
paint,_=shader('Alder White Edge Paint',(.78,.77,.72),.57)
base,_=shader('Alder Road Base',(.047,.045,.041),.94)

# Cross-section order is left-to-right on top, then back across the underside.
half=width/2
cross=[(-edge,0),(-half,0),(-half+.14,0),(0,0),(half-.14,0),(half,0),
       (edge,0),(edge,-thickness),(-edge,-thickness)]
materials=[verge,paint,asphalt,asphalt,paint,verge,base,base,base]
stride=len(cross)
verts=[position(i,w,z) for i in range(count) for w,z in cross]
faces=[(i*stride+j,i*stride+(j+1)%stride,((i+1)%count)*stride+(j+1)%stride,
        ((i+1)%count)*stride+j) for i in range(count) for j in range(stride)]
faces=[tuple(reversed(face)) for face in faces]
road=mesh('Alder_Track_Surface',render_group,verts,faces)
for m in dict.fromkeys(materials):
    road.data.materials.append(m)
uv=road.data.uv_layers.new(name='Road Distance')
repeats=round(lap/12)
for poly in road.data.polygons:
    i,j=divmod(poly.index,stride)
    poly.material_index=road.data.materials.find(materials[j].name)
    poly.use_smooth=j<6
    u0=(cross[j][0]+half)/width
    u1=(cross[(j+1)%stride][0]+half)/width
    v0=i/count*repeats
    v1=(i+1)/count*repeats
    for k,coord in zip(poly.loop_indices,[(u0,v1),(u1,v1),(u1,v0),(u0,v0)]):
        uv.data[k].uv=coord
# Sharp perimeter between top, base wall and underside.
for e in road.data.edges:
    a,b=e.vertices
    if a%stride==b%stride and a%stride in (0,6,7,8):
        e.use_edge_sharp=True

offsets=(-edge,0,edge)
cv=[position(i,w) for i in range(count) for w in offsets]
cf=[]
for i in range(count):
    for j in range(2):
        a=i*3+j
        b=((i+1)%count)*3+j
        cf.extend(((a,b+1,a+1),(a,b,b+1)))
collider=mesh('COL_Alder_Track',collision_group,cv,cf)
# Winding, manifold closure and per-section physical surface coverage.
bm=bmesh.new()
bm.from_mesh(road.data)
assert all(e.is_manifold for e in bm.edges) and bm.calc_volume(signed=True)>0
bm.free()
worst = min(collider.data.polygons, key=lambda p:p.normal.z)
assert worst.normal.z > .97, (tuple(worst.center), worst.normal.z)
tree=BVHTree.FromPolygons([Vector(v) for v in cv],cf,all_triangles=True)
for i in range(count):
    for w in (-edge+.05,0,edge-.05):
        x,y,z=position(i,w)
        hit=tree.ray_cast((x,y,z+1),(0,0,-1),2)[0]
        assert hit is not None and abs(hit.z-z)<.005, (i,w)

# Test projected ring edges for crossings, including between opposite sides of the road.
def validate_boundaries(offset):
    cells={}
    for side in (-1,1):
        ring=[Vector(position(i,side*offset)[:2]) for i in range(count)]
        for i,a in enumerate(ring):
            b=ring[(i+1)%count]
            for x in range(math.floor(min(a.x,b.x)/4),math.floor(max(a.x,b.x)/4)+1):
                for y in range(math.floor(min(a.y,b.y)/4),math.floor(max(a.y,b.y)/4)+1):
                    entries=cells.setdefault((x,y),[])
                    for prev_side,j,c,d in entries:
                        if side==prev_side and (i-j)%count in (0,1,count-1):
                            continue
                        assert intersect_line_line_2d(a,b,c,d) is None, (side,i,prev_side,j)
                    entries.append((side,i,a,b))
validate_boundaries(edge)
validate_boundaries(edge+2.05)

def curve(name,kind,count):
    data=bpy.data.curves.new(name,'CURVE')
    data.dimensions='3D'
    spline=data.splines.new(kind)
    points=spline.bezier_points if kind=='BEZIER' else spline.points
    points.add(count-1)
    spline.use_cyclic_u=True
    obj=bpy.data.objects.new(name,data)
    guides.objects.link(obj)
    return obj,points

center,points=curve('Centerline • Periodic Bézier','BEZIER',len(bezier))
for i,(p,right,left) in enumerate(bezier):
    bp=points[i]
    bp.co=p
    bp.handle_left_type=bp.handle_right_type='FREE'
    bp.handle_left=left
    bp.handle_right=right
for sign,name in ((1,'Left'),(-1,'Right')):
    _,points=curve('Guardrail alignment • '+name,'POLY',count)
    for i,p in enumerate(points):
        p.co=(*position(i,sign*(edge+1.05)),1)
road['Asphalt width m']=width
road['Shoulder each side m']=shoulder
road['Slab thickness m']=thickness
road['Centerline length m']=lap
road['UV V repeats per lap']=repeats

def camera(name,pos,aim,scale):
    data=bpy.data.cameras.new(name)
    cam=bpy.data.objects.new(name,data)
    presentation.objects.link(cam)
    cam.location=pos
    cam.rotation_euler=(Vector(aim)-cam.location).to_track_quat('-Z','Y').to_euler()
    data.type='ORTHO'
    data.ortho_scale=scale
    data.clip_end=1400
    return cam

scene.camera=camera('Circuit overview',(0,-265,410),(0,5,11),367)
detail=camera('Hairpin surface and shoulder',(-149,-29,78),(-88,72,17),66)
sun_data=bpy.data.lights.new('Sun','SUN')
sun_data.energy=3
sun_data.angle=.10
sun=bpy.data.objects.new('Sun',sun_data)
presentation.objects.link(sun)
sun.rotation_euler=(.55,-.50,-.6)
scene.world=bpy.data.worlds.new('Studio background')
scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.16,.19,.23,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.68
scene.render.engine='CYCLES'
scene.cycles.samples=26
scene.cycles.use_denoising=True
scene.render.resolution_x=1680
scene.render.resolution_y=1040
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.shading.color_type='MATERIAL'
            area.spaces.active.overlay.show_overlays=False

road.select_set(True)
collider.select_set(True)
bpy.context.view_layer.objects.active=road
bpy.ops.export_scene.fbx(filepath=str(unity/'Alder_Track.fbx'),use_selection=True,
    object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
    use_triangles=True,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
collider.select_set(False)
collider.hide_render=True
collider.hide_set(True)
guides.hide_viewport=True
scene.render.filepath='//Alder_Track_Overview.png'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(folder/'Alder_Track.blend'),compress=True)
heights=[p.z for p,_,_ in frames]
print(f'Verified {count} sections, {lap:.2f} m lap, {max(heights)-min(heights):.2f} m elevation range.')
if '--geometry-only' not in sys.argv:
    bpy.ops.render.render(write_still=True)
    scene.camera=detail
    scene.render.filepath=str(folder/'Alder_Track_Hairpin.png')
    bpy.ops.render.render(write_still=True)
