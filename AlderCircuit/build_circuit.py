"""Build Alder Circuit with Blender in background mode."""
import bisect
import math
import random
from collections import defaultdict
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from mathutils.kdtree import KDTree

HERE = Path(__file__).resolve().parent
ASSETS = HERE.parent / "Assets" / "Model" / "AlderCircuit"
LAP, WIDTH = 3800.0, 11.5
# Image-space centerline, starting on the foreground straight and heading right.
TRACE = [
    (660,925),(900,925),(1120,925),(1240,918),(1314,895),(1360,850),
    (1381,781),(1383,700),(1370,615),(1384,546),(1421,480),(1485,408),
    (1501,366),(1486,324),(1432,283),(1340,246),(1249,210),(1190,167),
    (1164,119),(1110,83),(1040,67),(875,64),(688,66),(532,73),(453,91),
    (399,119),(368,156),(367,188),(394,216),(449,239),(521,245),
    (586,233),(647,211),(704,198),(754,203),(817,230),(876,251),
    (968,261),(1045,277),(1090,312),(1101,349),(1088,402),(1065,464),
    (1029,512),(979,535),(922,541),(858,532),(796,504),(726,452),
    (664,413),(593,394),(526,394),(437,409),(333,427),(231,431),
    (149,447),(81,476),(39,523),(31,575),(46,662),(64,777),(88,866),
    (129,917),(194,930),(331,925),(503,925)
]
# A single aerial image is used as a plan guide, with modest vertical compression.
def raw(x, y):
    return Vector((x - 780, (505 - y)*.82))

def spline(p0,p1,p2,p3,t):
    return .5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+
               (-p0+3*p1-3*p2+p3)*t*t*t)

anchors = [raw(*p) for p in TRACE]
dense = [
    spline(anchors[i-1], anchors[i], anchors[(i+1)%len(anchors)],
           anchors[(i+2)%len(anchors)], k/36)
    for i in range(len(anchors)) for k in range(36)
]
dense.append(dense[0])
arc = [0.0]
for a, b in zip(dense[:-1], dense[1:]):
    arc.append(arc[-1]+(b-a).length)
scale = LAP/arc[-1]

def image_xy(x,y):
    return raw(x,y)*scale

def sample(s):
    d = (s % LAP)/scale
    i = min(len(arc)-2, bisect.bisect_right(arc,d)-1)
    return dense[i].lerp(dense[i+1], (d-arc[i])/(arc[i+1]-arc[i]))*scale

def grade(x,y):
    return 4.8 + 1.7*math.sin((x+60)/130) + 1.25*math.sin((y+90)/83) + .9*math.cos((x+y)/95)

def frame(s):
    p = sample(s)
    f = (sample(s+.65)-sample(s-.65)).normalized()
    n = Vector((-f.y,f.x))
    a = (p-sample(s-9)).normalized()
    b = (sample(s+9)-p).normalized()
    bank = max(-.082,min(.082,-(a.x*b.y-a.y*b.x)*.34))
    return p, f, n, bank

def position(s,w=0,h=0):
    p, _, n, bank = frame(s)
    x,y = p+n*w
    return (x,y,grade(*p)+bank*w+h)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
random.seed(208)

def collection(name):
    c=bpy.data.collections.new(name)
    scene.collection.children.link(c)
    return c

road=collection("01  Racing surface")
runoff=collection("02  Infield and runoff")
barriers=collection("03  Safety and fencing")
paddock=collection("04  Paddock and race control")
stands=collection("05  Spectator facilities")
woods=collection("06  Forest and landscaping")
collision=collection("07  Unity collision meshes")
guides=collection("08  Alignment and spawn")
shots=collection("09  Lighting and cameras")
collision.hide_render=True
collision.hide_viewport=True

def material(name,color,rough=.7,metal=0, texture=None):
    mat=bpy.data.materials.new(name)
    mat.diffuse_color=(*color,1)
    mat.use_nodes=True
    bs=mat.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*color,1)
    bs.inputs['Roughness'].default_value=rough
    bs.inputs['Metallic'].default_value=metal
    if texture:
        nodes,links = mat.node_tree.nodes,mat.node_tree.links
        world=nodes.new('ShaderNodeTexCoord')
        for label,freq,amp in [('Color',texture[0],texture[1]),('Aggregate',texture[2],texture[3])]:
            noise=nodes.new('ShaderNodeTexNoise')
            noise.label=label
            noise.inputs['Scale'].default_value=freq
            noise.inputs['Detail'].default_value=2
            links.new(world.outputs['Object'],noise.inputs['Vector'])
            if label=='Color':
                ramp=nodes.new('ShaderNodeValToRGB')
                ramp.color_ramp.elements[0].color=(*(c*(1-amp) for c in color),1)
                ramp.color_ramp.elements[1].color=(*(min(1,c*(1+amp)) for c in color),1)
                links.new(noise.outputs['Fac'],ramp.inputs[0])
                links.new(ramp.outputs[0],bs.inputs['Base Color'])
            else:
                bump=nodes.new('ShaderNodeBump')
                bump.inputs['Strength'].default_value=.30
                bump.inputs['Distance'].default_value=amp
                links.new(noise.outputs['Fac'],bump.inputs['Height'])
                links.new(bump.outputs[0],bs.inputs['Normal'])
    return mat

asphalt=material('Asphalt | graphite',(.078,.085,.099),.86,0,(.11,.25,43,.017))
pitmat=material('Asphalt | paddock',(.15,.155,.164),.84,0,(.12,.26,33,.01))
gravel=material('Gravel | warm limestone',(.54,.376,.184),.95,0,(.35,.22,25,.022))
grass=[material('Grass | '+name,color,.94,0,(.035,.31,14,.012)) for name,color in [
    ('meadow',(.24,.34,.083)),('sunlit',(.30,.39,.108)),('moss',(.182,.274,.072))]]
red=material('Kerb | vermilion',(.66,.039,.024),.69,0,(2,.14,24,.009))
white=material('Kerb | ivory',(.83,.81,.69),.72,0,(2,.11,24,.009))
paint=material('Paint | chalk',(.82,.84,.8),.64)
yellow=material('Paint | amber',(.91,.47,.035),.6)
rubber=material('Rubber | carbon',(.026,.031,.038),.9)
navy=material('Sign | midnight',(.018,.038,.069),.46)
steel=material('Metal | galvanized',(.35,.43,.45),.44,.58)
fence=material('Metal | fence',(.18,.23,.24),.68,.32)
cream=material('Building | limestone',(.63,.60,.5),.8)
concrete=material('Building | concrete',(.32,.35,.34),.83)
glass=material('Glass | blue grey',(.049,.14,.19),.22,.38)
roof=material('Roof | terracotta',(.58,.103,.047),.58)
roofLight=material('Roof | ridge',(.74,.181,.075),.61)
blue=material('Canvas | marine',(.029,.23,.46),.58)
teal=material('Canvas | teal',(.024,.32,.28),.62)
dirt=material('Path | sandstone',(.61,.51,.34),.92)
bark=material('Forest | bark',(.13,.074,.034),.91)
leaves=[material('Forest | '+name,c,.87) for name,c in [
    ('fir',(.062,.177,.086)),('pine',(.085,.248,.106)),('spruce',(.047,.139,.102)),
    ('tips',(.13,.288,.113)),('sage',(.196,.323,.113))]]

def make_mesh(name, group, points, faces, materials=(), ids=None, smooth=False, uv=None):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    group.objects.link(obj)
    for mat in materials:
        mesh.materials.append(mat)
    if ids is not None:
        mesh.polygons.foreach_set('material_index',ids)
    if smooth:
        mesh.polygons.foreach_set('use_smooth',[True]*len(mesh.polygons))
    if uv is not None:
        layer=mesh.uv_layers.new(name='UVMap')
        layer.uv.foreach_set('vector',[c for poly in mesh.polygons for val in uv(poly) for c in val])
    elif materials:
        layer=mesh.uv_layers.new(name='UVMap')
        layer.uv.foreach_set('vector',[c for poly in mesh.polygons for li in poly.loop_indices
                                      for c in planar(mesh.vertices[mesh.loops[li].vertex_index].co,poly.normal)])
    return obj

def planar(v,n):
    if abs(n.z)>.5:
        return v.x/4,v.y/4
    return (v.x if abs(n.y)>abs(n.x) else v.y)/4,v.z/4

HALF=WIDTH/2
EDGE=HALF+1.05
COUNT=2280
step=LAP/COUNT
stations=[i*step for i in range(COUNT)]
cached=[frame(s) for s in stations]

def row(i,w,h=0):
    p,_,n,bank=cached[i]
    x,y=p+n*w
    return x,y,grade(*p)+bank*w+h

def strip(name,group,profile,mats=(), pick=None, smooth=False, chosen=None):
    n=len(profile)
    points=[row(i,w,h) for i in range(COUNT) for w,h in profile]
    faces=[]; ids=[]; rings=[]
    for i in range(COUNT):
        if chosen and not chosen(i):
            continue
        for k in range(n-1):
            j=(i+1)%COUNT
            faces.append((i*n+k,j*n+k,j*n+k+1,i*n+k+1))
            ids.append(pick(i,k) if pick else 0)
            rings.append(i)
    if chosen:
        used=sorted({a for f in faces for a in f})
        # UVs read their source indices before the unused vertices are discarded.
        ids_map={a:i for i,a in enumerate(used)}
        faces=[tuple(ids_map[a] for a in f) for f in faces]
        points=[points[i] for i in used]
    def uv(poly):
        i=rings[poly.index]
        k=poly.index%(n-1)
        u=[profile[k][0],profile[k][0],profile[k+1][0],profile[k+1][0]]
        v=[i,i+1,i+1,i]
        return [(u[j]/4,v[j]*step/4) for j in range(4)]
    return make_mesh(name,group,points,faces,mats,ids if mats else None,smooth,uv if mats else None)

profile=[(-HALF,0),(-HALF*.67,.012),(0,.04),(HALF*.67,.012),(HALF,0)]
strip('Track_Asphalt',road,profile,[asphalt],smooth=True)
strip('COL_Asphalt',collision,profile)
for side,sign in [('Left',1),('Right',-1)]:
    p=sorted([(sign*HALF,0),(sign*(HALF+.24),.075),(sign*(EDGE-.13),.075),(sign*EDGE,-.018)])
    strip('Kerb_'+side,road,p,[red,white],lambda i,k:(i//3)%2)
    strip('COL_Kerb_'+side,collision,p)
    p=sorted([(sign*(HALF-.48),.018),(sign*(HALF-.34),.018)])
    strip('Edge_Line_'+side,road,p,[paint])

# Widens into gravel on the outside of the prominent bends.
TRAPS=[(145,738,19,64,45),(1265,209,22,60,50),(408,307,20,56,40),
       (1430,380,20,54,90),(38,520,16,65,44),(1215,920,12,60,40)]
tree=KDTree(COUNT)
for i,(p,*_) in enumerate(cached):
    tree.insert((*p,0),i)
tree.balance()

def nearest(p):
    return tree.find((p[0],p[1],0))

trap_sections=[]
for x,y,w,r,f in TRAPS:
    p=image_xy(x,y)
    _,i,_=nearest(p)
    _,_,n,_=cached[i]
    sign=1 if (p-cached[i][0]).dot(n)>0 else -1
    trap_sections.append((i,sign,w,r,f))

def gravel_width(i,sign):
    widths=[max(0,1-min(abs(i-j),COUNT-abs(i-j))*step/r)**.65*w
            for j,side,w,r,_ in trap_sections if sign==side]
    return max(widths,default=0)

def height_for_point(x,y):
    p=Vector((x,y))
    _,i,d=nearest(p)
    base=grade(x,y)
    blend=max(0,min(1,(d-EDGE)/22))
    blend=blend*blend*(3-2*blend)
    return row(i,(p-cached[i][0]).dot(cached[i][2]))[2]*(1-blend)+base*blend

outer=[[],[]]
runv=[]; runf=[]; runids=[]
for side,sign in enumerate((-1,1)):
    for i in range(COUNT):
        w=gravel_width(i,sign)
        near=row(i,sign*EDGE,-.018)
        mid=row(i,sign*(EDGE+1.3),-.052)
        if w<.35:
            w=0
        far=row(i,sign*(EDGE+2+w))
        far=(*far[:2],height_for_point(*far[:2]))
        outer[side].append(far)
        runv.extend([near,mid,far] if sign==1 else [far,mid,near])
    for i in range(COUNT):
        a=(side*COUNT+i)*3
        b=(side*COUNT+(i+1)%COUNT)*3
        is_gravel=gravel_width(i,sign)>.35 and gravel_width((i+1)%COUNT,sign)>.35
        for k in range(2):
            runf.append((a+k,b+k,b+k+1,a+k+1))
            runids.append(1 if is_gravel and k==(1 if sign==1 else 0) else 0)
make_mesh('Runoff_and_verges',runoff,runv,runf,[grass[0],gravel],runids,True)
for mid,name in enumerate(['Grass_Verges','Gravel']):
    pairs=[f for i,f in enumerate(runf) if runids[i]==mid]
    used=sorted({x for f in pairs for x in f})
    remap={x:i for i,x in enumerate(used)}
    make_mesh('COL_'+name,collision,[runv[i] for i in used],[tuple(remap[x] for x in f) for f in pairs])

# Constrained triangulation shares the exact outside edges of both verge ribbons.
outline=outer[0]+outer[1]
outline2=[Vector(v[:2]) for v in outline]
constraints=[(j*COUNT+i,j*COUNT+(i+1)%COUNT) for j in range(2) for i in range(COUNT)]
ribbon=[(i,(i+1)%COUNT,COUNT+(i+1)%COUNT,COUNT+i) for i in range(COUNT)]
xmin=math.floor(min(v.x for v in outline2))-240; xmax=math.ceil(max(v.x for v in outline2))+240
ymin=math.floor(min(v.y for v in outline2))-180; ymax=math.ceil(max(v.y for v in outline2))+260
grid=[Vector((x,y)) for x in range(xmin,xmax+1,15) for y in range(ymin,ymax+1,15)]
grid+=list(map(Vector,[(xmin,ymin),(xmin,ymax),(xmax,ymin),(xmax,ymax)]))
tv,_,tf,orig,_,source=delaunay_2d_cdt(outline2+grid,constraints,ribbon,0,.0001,True)
terrain_vertices=[(*p,outline[ids[0]][2] if ids and ids[0]<len(outline)
                   else height_for_point(*p)) for p,ids in zip(tv,orig)]
terrain_faces=[tuple(f) for f,ids in zip(tf,source) if not ids]
make_mesh('Meadow',runoff,terrain_vertices,terrain_faces,grass,
          None,True)
make_mesh('COL_Grass_Terrain',collision,terrain_vertices,terrain_faces)

class Batch:
    def __init__(self):
        self.points=[]; self.faces=[]; self.ids=[]; self.mats=[]
    def add(self, points, faces, mat):
        first=len(self.points)
        self.points.extend(points)
        self.faces.extend(tuple(first+i for i in f) for f in faces)
        if mat is not None:
            if mat not in self.mats:
                self.mats.append(mat)
            self.ids.extend([self.mats.index(mat)]*len(faces))
    def box(self,x,y,z,l,w,h,mat,angle=0):
        c,s=math.cos(angle),math.sin(angle)
        points=[(x+c*a-s*b,y+s*a+c*b,z+d) for d in (-h/2,h/2)
                for a,b in [(-l/2,-w/2),(l/2,-w/2),(l/2,w/2),(-l/2,w/2)]]
        self.add(points,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],mat)
    def beam(self,a,b,w,h,mat):
        a,b=Vector(a),Vector(b)
        mid=(a+b)/2
        d=(b-a).normalized()
        across=d.cross(Vector((0,0,1)))
        if across.length<.001:
            across=Vector((1,0,0))
        across.normalize()
        up=across.cross(d).normalized()
        corners=[tuple(p+across*x+up*y) for p in (a,b)
                 for x,y in [(-w/2,-h/2),(w/2,-h/2),(w/2,h/2),(-w/2,h/2)]]
        self.add(corners,[(0,1,2,3),(7,6,5,4),(4,5,1,0),(5,6,2,1),(6,7,3,2),(7,4,0,3)],mat)
    def cone(self,x,y,z,r1,r2,h,mat,n=7,spin=0):
        pts=[(x+math.cos(spin+i*math.tau/n)*r,y+math.sin(spin+i*math.tau/n)*r,z+dz)
             for r,dz in [(r1,0),(r2,h)] for i in range(n)]
        self.add(pts,[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+
                 [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],mat)
    def emit(self,name,group):
        if self.faces:
            return make_mesh(name,group,self.points,self.faces,self.mats,self.ids if self.mats else None)

# Safety hardware follows the nearest edge of each runoff, in modular batches.
for side in (-1,1):
    rail=Batch(); wall=Batch(); tire=Batch(); tirecol=Batch(); fenceBatch=Batch()
    def wallpoint(i,h):
        w=side*(EDGE+max(3.7,gravel_width(i,side)+2.8))
        x,y,_=row(i,w)
        return (x,y,height_for_point(x,y)+h)
    for i in range(0,COUNT,3):
        j=(i+3)%COUNT
        a,b=wallpoint(i,.85),wallpoint(j,.85)
        rail.beam(a,b,.26,.24,steel)
        rail.beam(wallpoint(i,.60),wallpoint(j,.60),.22,.15,steel)
        x,y,z=a
        rail.box(x,y,z-.37,.15,.16,1.05,fence)
        if i%6==0:
            fenceBatch.box(x,y,z+.63,.091,.091,2.65,fence)
            j2=(i+6)%COUNT
            for level in (1.12,1.64,2.15,2.7):
                fenceBatch.beam(wallpoint(i,level),wallpoint(j2,level),.024,.022,fence)
        # Continuous volume at the guardrail elevation.
        wall.beam(wallpoint(i,.67),wallpoint(j,.67),.32,1.30,None)
        if i%3==0 and gravel_width(i,side)>10:
            for k in range(3):
                t=(i+k)%COUNT
                tx,ty,tz=wallpoint(t,-.10)
                toward=(cached[t][0]-Vector((tx,ty))).normalized()
                tx+=toward.x*.72; ty+=toward.y*.72
                for level in range(3):
                    tire.cone(tx,ty,tz+level*.31,.58,.56,.29,rubber,9)
                tirecol.box(tx,ty,tz+.44,1.05,1.05,.92,None)
    tag='Left' if side==1 else 'Right'
    rail.emit('Guardrail_'+tag,barriers); fenceBatch.emit('Catch_Fence_'+tag,barriers)
    tire.emit('Tyre_Walls_'+tag,barriers)
    wall.emit('COL_Guardrail_'+tag,collision); tirecol.emit('COL_Tyres_'+tag,collision)

def text_object(value,name,group,location,size,mat,angle=0,upright=True):
    data=bpy.data.curves.new(name,'FONT')
    data.body=value; data.align_x='CENTER'; data.align_y='CENTER'; data.size=size
    data.extrude=.012
    obj=bpy.data.objects.new(name,data); group.objects.link(obj)
    obj.location=location; obj.rotation_euler=(math.pi/2 if upright else 0,0,angle)
    data.materials.append(mat)
    return obj

def world(x,y):
    x,y=image_xy(x,y)
    return x,y,height_for_point(x,y)

def gable(batch,x,y,z,l,w,h,mat=roof,angle=0):
    c,s=math.cos(angle),math.sin(angle)
    pts=[(x+c*a-s*b,y+s*a+c*b,z+d) for a in (-l/2,l/2)
         for b,d in ((-w/2,0),(w/2,0),(0,h))]
    batch.add(pts,[(0,2,1),(3,4,5),(0,3,5,2),(2,5,4,1),(0,1,4,3)],mat)
    batch.beam(pts[2],pts[5],.16,.14,roofLight if mat==roof else mat)

def building(name,ix,iy,l,w,floors,angle=0,terracotta=True):
    x,y,z=world(ix,iy); h=floors*3.1
    c,s=math.cos(angle),math.sin(angle)
    def at(a,b):
        return x+c*a-s*b,y+s*a+c*b
    m=Batch()
    m.box(x,y,z+h/2-.3,l,w,h+.6,cream,angle)
    m.box(x,y,z+.15,l+.5,w+.5,.5,concrete,angle)
    for floor in range(floors):
        dz=z+floor*3.1
        for side in (-1,1):
            for i in range(max(2,int(l/3.25))):
                a=(i-(max(2,int(l/3.25))-1)/2)*3.1
                q=at(a,side*(w/2+.015))
                m.box(*q,dz+1.71,1.67,.10,1.44,glass,angle)
                m.box(*q,dz+2.5,1.96,.25,.16,white,angle)
            if floor and side==-1:
                m.box(*at(0,-w/2-.7),dz+.16,l+1,1.65,.3,cream,angle)
                m.box(*at(0,-w/2-1.4),dz+1.08,l+1,.10,.10,steel,angle)
                for a in range(-int(l/2),int(l/2)+1,3):
                    m.box(*at(a,-w/2-1.4),dz+.62,.07,.09,.9,steel,angle)
        if floor:
            m.box(x,y,dz,l+.22,w+.23,.18,white,angle)
    if terracotta:
        gable(m,x,y,z+h,l+1.35,w+1.25,w*.28,roof,angle)
    else:
        m.box(x,y,z+h,l+.58,w+.58,.37,concrete,angle)
    m.emit(name,paddock)
    col=Batch(); col.box(x,y,z+h/2,l,w,h,None,angle); col.emit('COL_'+name,collision)

def tent(name,ix,iy,l,w,color):
    x,y,z=world(ix,iy)
    m=Batch()
    gable(m,x,y,z+2.95,l,w,1.9,color)
    for a in (-l/2+.15,l/2-.15):
        for b in (-w/2+.15,w/2-.15):
            m.box(x+a,y+b,z+1.5,.11,.11,3.1,steel)
    m.box(x,y+w/2-.12,z+1.35,l,.13,2.7,color)
    m.emit(name,paddock)

paving_boxes=[]
paving_paths=[]

def lot(name,ix,iy,l,w,angle=0):
    # Tessellated paving follows terrain rather than floating on hills.
    x,y,_=world(ix,iy); c,s=math.cos(angle),math.sin(angle)
    paving_boxes.append((x,y,l,w,c,s))
    nx=math.ceil(l/4); ny=math.ceil(w/4)
    pts=[]
    for j in range(ny+1):
        b=(j/ny-.5)*w
        for i in range(nx+1):
            a=(i/nx-.5)*l
            xx,yy=x+c*a-s*b,y+s*a+c*b
            pts.append((xx,yy,height_for_point(xx,yy)+.11))
    faces=[(i+j*(nx+1),i+j*(nx+1)+1,i+(j+1)*(nx+1)+1,i+(j+1)*(nx+1))
           for j in range(ny) for i in range(nx)]
    make_mesh(name,paddock,pts,faces,[pitmat],smooth=True)
    make_mesh('COL_Asphalt_'+name,collision,pts,faces)

def painted(s,w,offset=.002):
    a=abs(w)/HALF
    crown=.04+(.012-.04)*a/.67 if a<=.67 else .012*(1-a)/.33
    return position(s,w,crown+offset)

start=38.0
gridm=Batch()
for i in range(16):
    for j in range(3):
        s=start+(j-1)*.53
        w=(i-7.5)*.68
        if (i+j)%2==0:
            a=painted(s-.27,w-.34); b=painted(s+.27,w-.34)
            c=painted(s+.27,w+.34); d=painted(s-.27,w+.34)
            gridm.add([a,b,c,d],[(0,1,2,3)],paint)
for i in range(22):
    s=start-9-i*7.5
    w=(-1 if i%2 else 1)*2.68
    for a,b in [((-2.3,-1.25),(-2.3,1.25)),((-2.3,-1.25),(.25,-1.25)),((-2.3,1.25),(.25,1.25))]:
        gridm.beam(painted(s+a[0],w+a[1]),painted(s+b[0],w+b[1]),.11,.002,paint)
for i in range(0,44):
    s=start-155+i*4
    gridm.beam(painted(s,4.67),painted(s+2.3,4.67),.12,.002,yellow)
gridm.emit('Grid_and_start_markers',road)

lot('Paddock_Service_Yard',845,738,302,78)
lot('Pit_Apron',766,836,342,35)
lot('Race_Control_Plaza',473,734,95,32,.35)
lot('Medical_Access',688,629,32,48,-.40)

def service_path(name,anchors,width,material):
    controls=[image_xy(*p) for p in anchors]
    pts=[]
    for i in range(len(controls)-1):
        for k in range(16):
            pts.append(spline(controls[max(0,i-1)],controls[i],controls[i+1],controls[min(len(controls)-1,i+2)],k/16))
    pts.append(controls[-1])
    paving_paths.append((pts,width))
    verts=[]
    for i,p in enumerate(pts):
        d=(pts[min(len(pts)-1,i+1)]-pts[max(0,i-1)]).normalized()
        n=Vector((-d.y,d.x))
        for j in (-.5,0,.5):
            x,y=p+n*j*width
            verts.append((x,y,height_for_point(x,y)+.14))
    faces=[(i*3+j,i*3+j+3,i*3+j+4,i*3+j+1) for i in range(len(pts)-1) for j in range(2)]
    make_mesh(name,paddock,verts,faces,[material],smooth=True)
    make_mesh('COL_Asphalt_'+name,collision,verts,faces)

service_path('Pit_Access_Road',[(382,825),(497,802),(617,774),(708,743),(838,749)],11,pitmat)
service_path('East_Service_Road',[(1090,845),(1098,786),(1084,725),(1053,654),(1033,607)],8,pitmat)
service_path('Hotel_Walk',[(436,733),(518,726),(565,703),(621,697),(684,696)],3.5,dirt)
service_path('Infield_Service_Road',[(504,140),(541,139),(581,157),(637,153),(681,135)],5.0,pitmat)
building('Race_Hotel',495,665,45,19,3,.48)
building('Race_Hotel_Annex',539,628,24,15,2,.48)
building('Race_Office',668,613,25,16,1,.05)
building('Medical_Centre',711,565,33,15,1,-.11,False)
building('Pit_Garages',852,695,107,13,1,0,False)
building('Marshal_Cabin',1030,642,13,10,1,.08)
for i,(x,y,l,w,color) in enumerate([(811,632,20,12,blue),(847,629,18,12,blue),(1003,583,16,11,white),
    (1032,578,16,11,white),(1062,575,14,10,white),(566,122,15,9,white),(612,115,17,10,cream),
    (551,149,12,8,teal),(584,144,16,9,white)]):
    tent('Team_Canopy_%02d'%i,x,y,l,w,color)

pits=Batch()
x,y,z=world(852,691)
for i in range(13):
    xx=x+(i-6)*7.75
    pits.box(xx,y-6.62,z+1.42,5.2,.22,2.75,navy)
    for j in range(5):
        pits.box(xx,y-6.76,z+.42+j*.45,4.95,.066,.055,steel)
    pits.box(xx,y-6.9,z+2.68,5.4,.18,.28,roof if i%3==0 else teal)
for i in range(21):
    x,y,z=world(693+i*15,774+i%2*3)
    pits.box(x,y,z+.13,.096,3.4,.025,paint)
for i in range(14):
    px,py,pz=world(626+i*21,839)
    for side in (-1,1):
        yy=py+side*10
        pits.box(px,yy,height_for_point(px,yy)+.14,.12,3.8,.014,paint)
        pits.box(px+3.5,yy+side*1.9,height_for_point(px+3.5,yy+side*1.9)+.14,7,.12,.014,paint)
for i in range(4):
    x,y,z=world(822+i*24,691)
    pits.box(x,y,z+3.38,5.4,3.3,.23,steel)
    for side in (-1,1):
        pits.box(x,y+side*.76,z+3.54,4.9,1.32,.13,glass)
pits.emit('Garage_Doors_and_Service_Lines',paddock)

tower=Batch()
x,y,z=world(351,729)
for dx in (-4.1,4.1):
    for dy in (-2.6,2.6):
        tower.box(x+dx,y+dy,z+5,.4,.4,10,steel)
for side in (-1,1):
    tower.beam((x-4,y+2.55*side,z+.3),(x+4,y+2.55*side,z+9.9),.26,.26,steel)
    tower.beam((x+4,y+2.55*side,z+.3),(x-4,y+2.55*side,z+9.9),.26,.26,steel)
tower.box(x,y,z+19.3,9,6,21.5,navy)
tower.box(x,y,z+30.12,9.6,6.5,.45,roof)
tower.box(x,y-3.05,z+23.9,8.8,.17,.24,yellow)
tower.box(x,y-3.1,z+27.25,8.8,.16,3.4,teal)
tower.emit('Timing_Tower',paddock)
for t,hh,size,mat in [('ALDER',27.2,1.82,white),('LAP  /  12',22.8,1.17,white),
                       ('01   1:42.08',20.2,1,paint),('02   + 2.31',17.9,1,paint),
                       ('03   + 5.82',15.6,1,paint),('04   + 8.48',13.3,1,paint)]:
    text_object(t,'Timing_Display',paddock,(x,y-3.18,z+hh),size,mat)
tcol=Batch(); tcol.box(x,y,z+15,9,6,30,None); tcol.emit('COL_Timing_Tower',collision)

def bridge(name,s,span,brand,main=False):
    p,f,n,_=frame(s)
    angle=math.atan2(n.y,n.x)
    z=position(s)[2]
    b=Batch(); c=Batch()
    for side in (-1,1):
        q=p+n*span/2*side
        qz=height_for_point(*q)
        b.box(*q,(qz+z+7)/2,1.14,2.6,z+7-qz,steel,angle)
        b.box(*q,qz+.44,1.75,3,1.1,concrete,angle)
        c.box(*q,(qz+z+7)/2,1.32,2.6,z+7-qz,None,angle)
    b.box(*p,z+7.25,span+1.5,2.5,.5,concrete,angle)
    for side in (-1,1):
        for a in range(-int(span/2),int(span/2),3):
            q=p+n*a+f*(1.08*side)
            b.box(*q,z+8,.10,.10,1.2,steel,angle)
        q=p+f*(1.10*side)
        b.box(*q,z+8.55,span+1.5,.10,.10,steel,angle)
    q=p-f*1.22
    b.box(*q,z+7.73,span*(.98 if main else .72),.24,1.94 if main else 1.31,navy,angle)
    b.box(*q-f*.15,z+8.64 if main else z+8.30,span*.72,.04,.085,teal,angle)
    text_object(brand,name+'_Sign',paddock,(* (q-f*.14),z+7.74),1.45 if main else .85,white,angle+math.pi)
    b.emit(name,paddock); c.emit('COL_'+name,collision)

bridge('Start_Gantry',start,22,'A L D E R   /   C I R C U I T',True)
for name,x,y,span,brand in [('East_Footbridge',1448,445,29,'ALDER    /    EAST'),
                             ('Infield_Footbridge',839,526,27,'ALDER    /    INFIELD')]:
    _,i,_=nearest(image_xy(x,y))
    bridge(name,i*step,span,brand)

spectator=[navy,white,teal,blue,red,yellow,cream]
stands_footprints=[]
def grandstand(name,ix,iy,width,angle,rows=8,covered=False):
    x,y,z=world(ix,iy); c,s=math.cos(angle),math.sin(angle)
    def at(a,b):
        return x+c*a-s*b,y+s*a+c*b
    m=Batch(); people=Batch(); col=Batch()
    for j in range(rows):
        b=j*1.15
        floor=z+.5+j*.47
        m.box(*at(0,b),floor-.34,width,1.16,.68,concrete,angle)
        m.box(*at(0,b),floor+.06,width,.38,.14,navy,angle)
        for a in range(-int(width/2)+1,int(width/2),1):
            if a%12 in (0,1) or random.random()<.22:
                continue
            mat=random.choice(spectator)
            u,v=at(a+(random.random()-.5)*.55,b)
            people.box(u,v,floor+.28,.42,.30,.53,mat,angle)
            people.cone(u,v,floor+.55,.14,.13,.23,random.choice((cream,dirt,roofLight)),5)
    front,back=at(0,-1.1),at(0,rows*1.15-.65)
    for a in (-width/2+.25,width/2-.25):
        m.beam((*at(a,-.8),z+1.16),(*at(a,rows*1.15-1),z+1+rows*.47),.072,.075,steel)
    m.box(*front,z+.44,width, .20,.9,cream,angle)
    m.box(*back,z+rows*.47+.8,width,.14,.14,steel,angle)
    if covered:
        for a in (-width/2+.7,-width/6,width/6,width/2-.7):
            m.box(*at(a,rows*1.15-.9),z+rows*.47+1.9,.28,.3,3.7,steel,angle)
        m.box(*at(0,rows*.65),z+rows*.47+3.7,width+1.4,rows*1.19,.25,navy,angle)
        m.box(*at(0,rows*.09),z+rows*.47+3.64,width+1.4,.13,.35,teal,angle)
    m.emit(name,stands)
    people.emit(name+'_Crowd',stands)
    col.box(*at(0,(rows-1)*.575),z+rows*.235,width,rows*1.15,rows*.47,None,angle)
    col.emit('COL_'+name,collision)
    stands_footprints.append((x,y,width*.60))

grandstand('West_Grandstand',94,411,83,.39,9,True)
grandstand('Northwest_Grandstand',117,70,68,.52,9)
grandstand('Northeast_Grandstand',1429,165,75,-.51,8)
grandstand('East_Grandstand',1500,708,87,-math.pi/2,10,True)
grandstand('Infield_Bleachers',810,322,32,-.31,5)

def billboard(ix,iy,title,accent,angle=0,w=14):
    x,y,z=world(ix,iy); b=Batch()
    c,s=math.cos(angle),math.sin(angle)
    for k in (-w*.34,w*.34):
        b.box(x+c*k,y+s*k,z+1.55,.17,.17,3.2,steel)
    b.box(x,y,z+3.3,w,.26,2.12,accent,angle)
    text_object(title,'Sponsor_'+title,stands,(x+s*.16,y-c*.16,z+3.3),1.08,white,angle)
    b.emit('Billboard_'+title,stands)

billboard(1176,566,'SUMMIT',teal,-.10)
billboard(1340,111,'NORTHLINE',navy,-.27,18)
billboard(439,125,'APEX',roof,.29)
billboard(280,892,'ALDER MOTOR CLUB',navy,.03,22)
billboard(1314,747,'RIDGE TYRES',navy,math.pi*.42,18)

props=Batch(); rocks=Batch()
for i in range(39):
    ix,iy=random.uniform(650,1044),random.uniform(719,781)
    x,y,z=world(ix,iy)
    body=random.choice((white,blue,roof,yellow,teal,navy))
    angle=random.choice((0,math.pi/2))
    props.box(x,y,z+.66,4.45,1.92,1.03,body,angle)
    props.box(x,y,z+1.31,2.21,1.75,.66,glass,angle)
    for a in (-1.39,1.39):
        for b in (-.91,.91):
            c,s=math.cos(angle),math.sin(angle)
            props.box(x+c*a-s*b,y+s*a+c*b,z+.36,.67,.28,.65,rubber,angle)
props.emit('Paddock_Vehicles',paddock)

# Canopies are joined per world tile for draw calls and frustum culling.
forest=defaultdict(Batch)
no_trees=[(280,542,560,871),(625,551,1118,897),(490,91,642,178)]
occupied=[]
for _ in range(12000):
    ix,iy=random.uniform(-270,1825),random.uniform(-420,1270)
    x,y,z=world(ix,iy)
    if not (xmin+7<x<xmax-7 and ymin+7<y<ymax-7):
        continue
    if any(a<ix<c and b<iy<d for a,b,c,d in no_trees):
        continue
    if any(abs((x-a)*c+(y-b)*s)<l/2+3 and abs(-(x-a)*s+(y-b)*c)<w/2+3
           for a,b,l,w,c,s in paving_boxes):
        continue
    if any((x-q.x)**2+(y-q.y)**2<(w*.5+3)**2 for path,w in paving_paths for q in path):
        continue
    if any((x-a)**2+(y-b)**2<r*r for a,b,r in stands_footprints):
        continue
    _,k,dist=nearest((x,y)); p,_,n,_=cached[k]
    side=1 if (Vector((x,y))-p).dot(n)>0 else -1
    clear=EDGE+9+gravel_width(k,side)
    if dist<clear:
        continue
    density=.42+.18*math.sin(ix*.025+iy*.026)+.24*math.cos(ix*.017-iy*.019)
    if random.random()>density:
        continue
    if any((x-a)**2+(y-b)**2<15 for a,b in occupied[-650:]):
        continue
    occupied.append((x,y))
    h=random.uniform(5.7,14.6); r=h*random.uniform(.21,.32)
    m=forest[(math.floor(x/85),math.floor(y/85))]
    m.cone(x,y,z-.27,h*.045,h*.031,h*.41,bark,6)
    color=random.choice(leaves)
    spin=random.random()
    for j in range(3):
        radius=r*(1-j*.204)
        m.cone(x,y,z+h*(.19+j*.224),radius,.033,h*(.50-j*.047),
               color if j<2 else random.choice((color,leaves[3],leaves[4])),6,spin+j*.31)
    if len(occupied)%4==0:
        radius=random.uniform(.28,1.2)
        rocks.cone(x+r,y+r,z-.22,radius,radius*.42,radius*.83,random.choice((cream,concrete,dirt)),6,spin)
for (x,y),m in forest.items():
    m.emit('Forest_%+03d_%+03d'%(x,y),woods)
rocks.emit('Field_Stone_Clusters',woods)

# Editable alignment guide and Unity spawn. The render mesh is regenerated from TRACE.
# Check continuity and driveable surface coverage at regular intervals around the lap.
from mathutils.bvhtree import BVHTree
def bvh(name):
    m=bpy.data.objects[name].data
    return BVHTree.FromPolygons([v.co for v in m.vertices],[tuple(f.vertices) for f in m.polygons])

asphalt_bvh=bvh('COL_Asphalt')
grass_bvh=bvh('COL_Grass_Terrain')
runoff_bvh=bvh('Runoff_and_verges')
max_cross_slope=0
for i in range(0,COUNT,3):
    for lateral in (-5.4,0,5.4):
        x,y,z=row(i,lateral)
        point,normal,_,_=asphalt_bvh.ray_cast((x,y,z+4),(0,0,-1),6)
        assert point is not None and normal.z>.96, ('road',i,lateral)
        assert grass_bvh.ray_cast((x,y,z+.5),(0,0,-1),.48)[0] is None, ('overlapping terrain',i,lateral)
    for side in (-1,1):
        x,y,z=row(i,side*(EDGE+.5))
        assert runoff_bvh.ray_cast((x,y,z+2),(0,0,-1),4)[0] is not None, ('verge',i,side)
    max_cross_slope=max(max_cross_slope,abs(cached[i][3]))
print(f'Lap geometry verified at {len(range(0,COUNT,3))} cross sections. Peak banking {math.degrees(math.atan(max_cross_slope)):.2f} degrees.')

curve=bpy.data.curves.new('Alignment Centerline','CURVE')
curve.dimensions='3D'
poly=curve.splines.new('POLY')
poly.points.add(COUNT-1)
for i,point in enumerate(poly.points):
    point.co=(*row(i,0,.05),1)
poly.use_cyclic_u=True
alignment=bpy.data.objects.new('Alignment_Centerline_3800m',curve)
guides.objects.link(alignment)
alignment.hide_render=True
alignment.hide_set(True)
alignment['design_length_m']=LAP
alignment['road_width_m']=WIDTH

spawn=bpy.data.objects.new('Spawn_Start',None)
guides.objects.link(spawn)
spawn.empty_display_type='ARROWS'
spawn.location=position(start-12,-.65,.85)
_,spawn_f,_,_=frame(start-12)
spawn.rotation_euler.z=math.atan2(spawn_f.y,spawn_f.x)-math.pi/2

def camera(name,point,target,lens):
    data=bpy.data.cameras.new(name)
    data.clip_end=4000
    data.lens=lens
    cam=bpy.data.objects.new(name,data)
    shots.objects.link(cam)
    cam.location=point
    cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    return cam

overview=camera('Aerial  |  circuit overview',(25,-710,1260),(0,0,5),40)
paddock_cam=camera('Aerial  |  race control',(-229,-458,200),world(636,745),39)
p,forward,_,_=frame(start-16)
cx,cy=p-forward*8
chase=camera('Chase  |  start grid',(cx,cy,grade(*p)+3.8),
             position(start+12,-.55,1.25),25)
_,turn,_=nearest(image_xy(1060,310))
p,forward,_,_=frame(turn*step-19)
cx,cy=p-forward*8
camera('Chase  |  infield braking zone',(cx,cy,grade(*p)+3.8),
       position(turn*step+18,0,1.25),27)

sun_data=bpy.data.lights.new('Late afternoon','SUN')
sun_data.energy=2.25; sun_data.angle=math.radians(9); sun_data.color=(1,.88,.72)
sun=bpy.data.objects.new('Late afternoon',sun_data)
shots.objects.link(sun)
sun.rotation_euler=(math.radians(29),math.radians(-26),math.radians(-31))
scene.world=bpy.data.worlds.new('Soft blue sky')
scene.world.use_nodes=True
bg=scene.world.node_tree.nodes.get('Background')
bg.inputs[0].default_value=(.44,.57,.70,1); bg.inputs[1].default_value=.58

scene.render.engine='CYCLES'
scene.cycles.samples=32
scene.cycles.use_denoising=True
scene.cycles.max_bounces=5
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.view_settings.exposure=.43
scene.render.resolution_x=1680
scene.render.resolution_y=1100
scene.render.resolution_percentage=100
scene.camera=overview
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.clip_end=4000
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.shading.color_type='MATERIAL'
            area.spaces.active.overlay.show_overlays=False

source=bpy.data.texts.new('Rebuild source  |  build_circuit.py')
source.write(Path(__file__).read_text(encoding='utf-8-sig'))
scene['track_scale']='1 Blender unit = 1 metre'
scene['design_source']='Layout traced from supplied perspective image. Elevation is art-directed.'
assert len(terrain_faces)>0
assert all(p.normal.z>.7 for p in bpy.data.objects['COL_Asphalt'].data.polygons)
assert abs(sum((Vector(row(i,0))-Vector(row((i+1)%COUNT,0))).length for i in range(COUNT))-LAP)<2

# Volumes are visible only during export and remain separate from rendering meshes.
collision.hide_viewport=False
bpy.ops.object.select_all(action='DESELECT')
for group in (road,runoff,barriers,paddock,stands,woods,collision):
    for obj in list(group.objects):
        if obj.type=='FONT':
            obj.select_set(True)
            bpy.context.view_layer.objects.active=obj
            bpy.ops.object.convert(target='MESH')
            bpy.context.object.select_set(False)
for group in (road,runoff,barriers,paddock,stands,woods,collision):
    for obj in group.objects:
        obj.select_set(True)
spawn.select_set(True)
bpy.context.view_layer.objects.active=spawn
bpy.ops.export_scene.fbx(filepath=str(ASSETS/'Alder_Circuit.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_UNITS', use_custom_props=True,
                         mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False,
                         use_triangles=True)
bpy.ops.object.select_all(action='DESELECT')
collision.hide_viewport=True
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Alder_Circuit.blend'),compress=True)

if '--' in __import__('sys').argv and 'render' in __import__('sys').argv:
    for cam,name,percent in [(overview,'Alder_Overview',90),(paddock_cam,'Alder_Paddock',82),(chase,'Alder_Chase',80)]:
        scene.camera=cam
        scene.render.resolution_percentage=percent
        scene.render.filepath=str(HERE/(name+'.png'))
        bpy.ops.render.render(write_still=True)
