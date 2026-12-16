"""Create a solid terrain using the standalone road's actual mesh as the datum."""
import math
import random
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt
from mathutils.kdtree import KDTree

here=Path(__file__).resolve().parent
output=here.parents[1]/'Assets'/'Model'/'Terrain'
roadfile=here.parent/'TrackOnly'/'Alder_Track.blend'
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(str(roadfile)) as (source,target):
    target.objects=['Alder_Track_Surface']
road=target.objects[0]
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.collection.objects.link(road)
stride=9
edges=[(road.data.vertices[i].co.copy(),road.data.vertices[i+6].co.copy())
       for i in range(0,len(road.data.vertices),stride)]
count=len(edges)
centers=[(a+b)*.5 for a,b in edges]
normal=[(b-a).xy.normalized() for a,b in edges]
bank=[(b.z-a.z)/(b-a).xy.length for a,b in edges]
half=(edges[0][1]-edges[0][0]).xy.length*.5
thickness=.34
distance=[0.]
for a,b in zip(centers,centers[1:]+centers[:1]):
    distance.append(distance[-1]+(a-b).xy.length)
lap=distance[-1]
tree=KDTree(count)
for i,p in enumerate(centers):
    tree.insert((p.x,p.y,0),i)
tree.balance()

def nearest(x,y):
    return tree.find((x,y,0))

def smooth(a,b,value):
    t=min(1,max(0,(value-a)/(b-a)))
    return t*t*(3-2*t)

def hill(x,y,cx,cy,sx,sy,amplitude):
    return amplitude*math.exp(-((x-cx)/sx)**2-((y-cy)/sy)**2)

def natural(x,y):
    meadow=.84*math.sin(x*.068+y*.017)+.63*math.cos(y*.103-x*.026)
    meadow+=.51*math.sin(x*.116+y*.122)
    h=5.1+.048*(y+110)+meadow
    for params in [(-63,-30,31,27,9.3),(33,11,37,28,8.1),
                   (79,78,26,33,9.8),(-114,50,32,43,8.5),(-53,112,23,21,7.3),
                   (140,71,25,37,8.5)]:
        h+=hill(x,y,*params)
    # Keep a continuous outer ridge, with lower saddles and distinct rounded peaks.
    radius=math.hypot(x/217,(y-12)/177)
    a=math.atan2((y-12)/177,x/217)
    ridge=math.exp(-((radius-1.03)/.17)**2)
    h+=ridge*(14.8+3.1*math.sin(a*5+.45)+1.9*math.cos(9*a+.4))
    # Level areas for the existing paddock and northeast service buildings.
    for cx,cy,rx,ry,z in [(-8,-70,56,26,6.4),(98,98,23,12,16.5)]:
        t=1-smooth(.64,1.36,math.hypot((x-cx)/rx,(y-cy)/ry))
        h+=t*(z-h)
    return h

def terrain_height(x,y):
    _,i,d=nearest(x,y)
    p=centers[i]
    offset=(Vector((x,y))-p.xy).dot(normal[i])
    edge_z=p.z+bank[i]*math.copysign(half,offset)
    blend=smooth(half+.06,half+27,d)
    # Low blending zone near the road, with shallow embankments flanking the cut.
    bank_height=edge_z-.065+2.6*smooth(half+1.8,half+14,d)
    return bank_height*(1-blend)+natural(x,y)*blend

# Move the outside rail back along the back straight and keep broad driveable
# grass runoffs at three corners. Two gravel traps retain their own material.
# Side −1 is right. The last column selects gravel.
runoffs=[]
for x,y,side,length,w,gravel in [(-104,113,-1,49,11,True),(-161,-18,-1,38,8,False),
                                 (159,27,-1,47,12,True),(143,-77,-1,43,9,False),
                                 (85,88,1,49,10,False),(0,134,-1,86,10,False)]:
    _,i,_=nearest(x,y)
    runoffs.append((distance[i],side,length,w,gravel))

def runoff(i,side):
    width=0.
    gravel=False
    for location,s,length,maximum,sand in runoffs:
        if s!=side:
            continue
        delta=abs(distance[i]-location)
        delta=min(delta,lap-delta)
        extent=maximum*(1-smooth(.15,1,delta/length))
        if extent>width:
            width,gravel=extent,sand
    if width<.4:
        return 0.,False
    # Leave a clear margin from nonadjacent road segments.
    p=centers[i].xy+normal[i]*side*(half+1.25)
    for _,j,d in tree.find_range((p.x,p.y,0),half+width+3):
        separation=abs(distance[i]-distance[j])
        if min(separation,lap-separation)>31:
            width=min(width,max(0,d-half-2))
    return width,gravel

def at(i,lateral,z):
    p=centers[i].xy+normal[i]*lateral
    return (p.x,p.y,z)

def ring_point(i,side,band):
    edge_z=edges[i][int(side==1)].z
    if band==0:
        return at(i,side*(half+.018),edge_z-thickness-.11)
    if band==1:
        return at(i,side*(half+.073),edge_z-.058)
    width=runoff_width[side][i]
    lateral=side*(half+(1.25 if band==2 else 1.55+width))
    x,y,_=at(i,lateral,0)
    z=terrain_height(x,y)
    if width>.4:
        # Keep each runoff broadly level while easing into the outer banks.
        blend=.70*smooth(.4,2.5,width)
        z=(1-blend)*z+blend*(edge_z-.18+(.12 if band==3 else 0))
    return x,y,z

runoff_width,gravel_bed={},{}
for side in (-1,1):
    runoff_width[side],gravel_bed[side]=zip(*(runoff(i,side) for i in range(count)))
rings={(side,band):[ring_point(i,side,band) for i in range(count)]
       for side in (-1,1) for band in range(4)}
# Irregular rounded map perimeter, with tapered sides down to a closed underside.
def outer_point(angle):
    a,b=math.cos(angle),math.sin(angle)
    r=1+.031*math.cos(5*angle+.4)+.018*math.sin(11*angle)+.035*math.sin(3*angle)
    return (258*r*math.copysign(abs(a)**.80,a),12+213*r*math.copysign(abs(b)**.80,b))
outer_count=176
outer_xy=[outer_point(i*math.tau/outer_count) for i in range(outer_count)]
outer=[(x,y,natural(x,y)-2.6) for x,y in outer_xy]
outline=rings[-1,3]+rings[1,3]+outer
segments=[]
for offset,length in [(0,count),(count,count),(2*count,outer_count)]:
    segments.extend((offset+i,offset+(i+1)%length) for i in range(length))
excluded=[(i,(i+1)%count,count+(i+1)%count,count+i) for i in range(count)]

def contains(x,y,polygon):
    inside=False
    for (ax,ay),(bx,by) in zip(polygon,polygon[1:]+polygon[:1]):
        if (ay>y)!=(by>y) and x < ax+(y-ay)*(bx-ax)/(by-ay):
            inside=not inside
    return inside

rng=random.Random(208)
grid=[]
for y in range(-211,234,6):
    for x in range(-269,270,6):
        p=Vector((x+rng.uniform(-1.84,1.84),y+rng.uniform(-1.84,1.84)))
        if not contains(*p,outer_xy):
            continue
        point,i,d=nearest(*p)
        offset=(p-point.xy).dot(normal[i])
        side=1 if offset>=0 else -1
        if d>half+2.05+runoff_width[side][i]:
            grid.append(p)
verts2,_,polys,original,_,sources=delaunay_2d_cdt(
    [Vector(v[:2]) for v in outline]+grid,segments,excluded,0,.00001,True)
outline_map={}
vertices=[]
for idx,(p,orig) in enumerate(zip(verts2,original)):
    pinned=[i for i in orig if i<len(outline)]
    if pinned:
        for i in pinned:
            outline_map[i]=idx
        vertices.append(outline[pinned[0]])
    else:
        vertices.append((p.x,p.y,terrain_height(p.x,p.y)))
assert len(outline_map)==len(outline)
faces=[]
indices=[]

def add(face,mat):
    faces.append(face)
    indices.append(mat)

# Material palettes use broad height/slope shading rather than randomly colored triangles.
for poly,source in zip(polys,sources):
    if source:
        continue
    a,b,c=[Vector(vertices[i]) for i in poly]
    x,y,z=(a+b+c)/3
    if not contains(x,y,outer_xy):
        continue
    slope=abs((b-a).cross(c-a).normalized().z)
    radius=math.hypot(x/231,(y-12)/187)
    pattern=.53*math.sin(.064*x+.049*y)+.47*math.cos(.109*y-.031*x)
    if slope<.925:
        mat=2 if pattern>-.25 else 3
    elif radius>.84 or z>20:
        mat=3 if pattern>.13 else 4
    else:
        mat=0 if pattern>.34 else 1 if pattern>-.47 else 2
    add(tuple(poly),mat)

rim={}
for side in (-1,1):
    rim[side,3]=[outline_map[(0 if side==-1 else count)+i] for i in range(count)]
    for band in range(3):
        start=len(vertices)
        vertices.extend(rings[side,band])
        rim[side,band]=list(range(start,start+count))
    for band in range(3):
        a,b=rim[side,band],rim[side,band+1]
        for i in range(count):
            j=(i+1)%count
            width=min(runoff_width[side][i],runoff_width[side][j])
            mat=7 if band==0 else 2
            if band==2 and width>.45:
                mat=5+(i//21%3==0) if gravel_bed[side][i] else 1
            add((a[i],a[j],b[j],b[i]),mat)
a,b=rim[-1,0],rim[1,0]
for i in range(count):
    j=(i+1)%count
    add((a[i],a[j],b[j],b[i]),7)

last=[outline_map[2*count+i] for i in range(outer_count)]
base_z=min(v[2] for v in vertices)-8.5
for step in range(1,5):
    t=step/4
    begin=len(vertices)
    for i,(x,y,z) in enumerate(outer):
        # Rough horizontal layers with sloping shoulders and no vertical perimeter.
        drift=t*.095+.009*math.sin(i*.21+step)*math.sin(t*math.pi)
        height=(1-t)*z+t*base_z+math.sin(i*.22+.4)*1.1*math.sin(t*math.pi)
        vertices.append((x*(1-drift),12+(y-12)*(1-drift),height))
    current=list(range(begin,begin+outer_count))
    for i in range(outer_count):
        j=(i+1)%outer_count
        add((last[i],last[j],current[j],current[i]),[3,8,9,8][step-1])
    last=current
center=len(vertices)
vertices.append((0,12,base_z))
for i in range(outer_count):
    add((last[i],last[(i+1)%outer_count],center),9)

data=bpy.data.meshes.new('SM_Alder_NaturalTerrain')
data.from_pydata(vertices,[],faces)
data.update()
specs=[
    ('Meadow Sunlit',(.29,.48,.059)),('Meadow Green',(.212,.37,.050)),
    ('Yellow Green Slope',(.265,.355,.065)),('Hill Green',(.129,.266,.054)),
    ('Hill Shadow',(.090,.206,.055)),('Runoff Sand',(.66,.48,.254)),
    ('Runoff Sand Light',(.735,.559,.323)),('Trench Subsoil',(.25,.186,.101)),
    ('Weathered Earth',(.246,.176,.108)),('Bedrock',(.159,.121,.087))]
for name,color in specs:
    material=bpy.data.materials.new('M_Terrain_'+name.replace(' ',''))
    material.diffuse_color=(*color,1)
    material.use_nodes=True
    bs=material.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*color,1)
    bs.inputs['Roughness'].default_value=.92
    nodes=material.node_tree.nodes
    links=material.node_tree.links
    coord=nodes.new('ShaderNodeTexCoord')
    noise=nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value=5 if 'Sand' in name else 2.5
    links.new(coord.outputs['Object'],noise.inputs['Vector'])
    bump=nodes.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value=.22
    bump.inputs['Distance'].default_value=.034
    links.new(noise.outputs['Fac'],bump.inputs['Height'])
    links.new(bump.outputs['Normal'],bs.inputs['Normal'])
    data.materials.append(material)
uv=data.uv_layers.new(name='Terrain XY')
for p,mat in zip(data.polygons,indices):
    p.material_index=mat
    for loop in p.loop_indices:
        co=data.vertices[data.loops[loop].vertex_index].co
        uv.data[loop].uv=(co.x/8,co.y/8)

bm=bmesh.new()
bm.from_mesh(data)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
assert all(e.is_manifold for e in bm.edges),sum(not e.is_manifold for e in bm.edges)
assert bm.calc_volume(signed=True)>0
bm.to_mesh(data)
bm.free()
assert not data.validate()
obj=bpy.data.objects.new(data.name,data)
scene.collection.objects.link(obj)
obj.asset_mark()

# Check that no terrain enters the closed asphalt slab at every station and across its width.
terrain_bvh=BVHTree.FromPolygons([v.co for v in data.vertices],[list(p.vertices) for p in data.polygons])
for i,p in enumerate(centers):
    for offset in (-half,-half*.5,0,half*.5,half):
        x,y,z=at(i,offset,p.z+bank[i]*offset)
        contact=terrain_bvh.ray_cast((x,y,z+90),(0,0,-1),150)[0]
        assert contact is not None and contact.z<z-thickness+.004,(i,offset,contact,z)
obj['Aligned to']=f'Alder_Track_Surface, {2*half:.2f} m including paved shoulders'
obj['Installation origin']='Shared world origin with Alder_Track.fbx'
obj['Validated cross sections']=count
obj['Topographic vertices']=len(data.vertices)
road.hide_set(True)
road.hide_render=True
bpy.context.view_layer.objects.active=obj
obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(output/'SM_Alder_NaturalTerrain.fbx'),use_selection=True,
    object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
    use_triangles=True,add_leaf_bones=False,bake_anim=False,use_custom_props=True)

def camera(name,target,offset,scale):
    camera_data=bpy.data.cameras.new(name)
    cam=bpy.data.objects.new(name,camera_data)
    scene.collection.objects.link(cam)
    cam.location=Vector(target)+Vector(offset)
    cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    camera_data.type='ORTHO'
    camera_data.ortho_scale=scale
    camera_data.clip_end=1700
    return cam

scene.camera=camera('Topography overview',(0,17,4),(22,-310,365),588)
sun_data=bpy.data.lights.new('West sunlight','SUN')
sun_data.energy=3.05
sun_data.angle=.115
sun=bpy.data.objects.new('West sunlight',sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler=(.72,-.66,-.32)
world=bpy.data.worlds.new('Muted sky')
world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.26,.36,.46,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.57
scene.world=world
scene.render.engine='CYCLES'
scene.cycles.samples=24
scene.cycles.use_denoising=True
scene.render.resolution_x=1800
scene.render.resolution_y=1230
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.clip_end=1600
            view.shading.color_type='MATERIAL'
            view.region_3d.view_perspective='CAMERA'
            view.overlay.show_overlays=False
scene.render.filepath='//Alder_Terrain_Overview.png'
road_data=road.data
bpy.data.objects.remove(road,do_unlink=True)
if not road_data.users:
    bpy.data.meshes.remove(road_data)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(here/'Alder_Terrain.blend'),compress=True)
print(f'Verified {count} road cross sections, {len(data.vertices)} vertices; terrain Z {base_z:.2f} to {max(v[2] for v in vertices):.2f}',flush=True)

# The integrated scene places its kerbs, rails and AI line at every third road section.
alignment = here.parents[1] / 'Assets' / 'Scenes' / 'AlderIntegrated' / 'TrackAlignment.csv'
with alignment.open('w', encoding='ascii', newline='\n') as csv:
    for i in range(0, count, 3):
        row = (*centers[i], *edges[i][0], *edges[i][1],
               2.05 + runoff_width[-1][i], 2.05 + runoff_width[1][i])
        csv.write(','.join(f'{value:.5f}' for value in row) + '\n')

if '--geometry-only' not in sys.argv:
    bpy.ops.render.render(write_still=True)
    with bpy.data.libraries.load(str(roadfile)) as (source,target):
        target.objects=['Alder_Track_Surface']
    check_road=target.objects[0]
    scene.collection.objects.link(check_road)
    check_road.hide_render=False
    scene.render.filepath='//Alder_Terrain_Alignment.png'
    bpy.ops.render.render(write_still=True)
