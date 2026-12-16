"""Build independent low-poly paddock decoration assets."""
import math
from pathlib import Path

import bpy
from mathutils import Euler, Vector

HERE=Path(__file__).resolve().parent
OUT=HERE.parents[1]/'Assets'/'Model'/'Decor'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'

def material(name,color,rough=.60,metalness=0,emit=0):
    m=bpy.data.materials.new('M_Decor_'+name)
    m.diffuse_color=(*color,1)
    m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Roughness'].default_value=rough
    p.inputs['Metallic'].default_value=metalness
    if emit:
        p.inputs['Emission Color'].default_value=(*color,1)
        p.inputs['Emission Strength'].default_value=emit
    return m

steel=material('GalvanizedSteel',(.44,.50,.54),.34,.66)
dark=material('GraphiteFrame',(.049,.073,.094),.51,.51)
base=material('ConcreteFooting',(.43,.41,.36),.87)
white=material('WarmWhite',(.88,.87,.79),.58)
black=material('DisplayBlack',(.012,.017,.022),.54)
amber=material('TimingAmber',(.98,.345,.029),.41,0,.65)
red=material('RacingRed',(.78,.027,.024),.52)
signal=material('StartSignalRed',(.88,.022,.012),.33,0,.76)
yellow=material('WarningYellow',(.96,.61,.049),.52)
asphalt=material('NavyEnamel',(.042,.107,.163),.50)
glass=material('CameraLens',(.032,.18,.22),.19,.45)
class Mesh:
    def __init__(self):
        self.v,self.f,self.ids,self.materials,self.uvs=[],[],[],[],[]
    def add(self,vertices,faces,m,uv=None):
        start=len(self.v)
        self.v.extend(vertices)
        materials=m if isinstance(m,list) else [m]*len(faces)
        for mat in dict.fromkeys(materials):
            if mat not in self.materials:
                self.materials.append(mat)
        self.f.extend(tuple(start+i for i in face) for face in faces)
        self.ids.extend(self.materials.index(mat) for mat in materials)
        self.uvs.extend(uv if uv is not None else [None]*len(faces))
    def box(self,p,size,mat,rotation=None):
        w,d,h=[x/2 for x in size]
        vertices=[Vector((x*w,y*d,z*h)) for z in (-1,1)
            for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]]
        origin=Vector(p)
        if rotation is not None:
            vertices=[rotation @ v for v in vertices]
        self.add([origin+v for v in vertices],
            [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],mat)
    def beam(self,a,b,w,mat,d=None):
        a,b=Vector(a),Vector(b)
        q=(b-a).to_track_quat('Z','Y')
        self.box((a+b)*.5,(w,w if d is None else d,(b-a).length),mat,q)
    def tube(self,a,b,r1,r2,mat,sides=8):
        a,b=Vector(a),Vector(b)
        q=(b-a).to_track_quat('Z','Y')
        verts=[p+q@Vector((r*math.cos(i*math.tau/sides),r*math.sin(i*math.tau/sides),0))
               for p,r in ((a,r1),(b,r2)) for i in range(sides)]
        faces=[tuple(reversed(range(sides))),tuple(range(sides,2*sides))]
        faces.extend((i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides))
        self.add(verts,faces,mat)
    def finish(self,name,collection):
        data=bpy.data.meshes.new(name)
        data.from_pydata(self.v,[],self.f)
        data.update()
        assert not data.validate(),name
        for mat in self.materials:
            data.materials.append(mat)
        uv=data.uv_layers.new(name='UVMap') if any(self.uvs) else None
        for p,idx,coords in zip(data.polygons,self.ids,self.uvs):
            p.material_index=idx
            if coords is not None:
                for loop,co in zip(p.loop_indices,coords):
                    uv.data[loop].uv=co
        obj=bpy.data.objects.new(name,data)
        collection.objects.link(obj)
        return obj

def footing(batch,x,y,width=.82,depth=.76):
    batch.box((x,y,.11),(width,depth,.22),base)
    batch.box((x,y,.246),(width*.72,depth*.74,.052),dark)
    for dx in (-.26*width,.26*width):
        for dy in (-.28*depth,.28*depth):
            batch.tube((x+dx,y+dy,.27),(x+dx,y+dy,.303),.039,.035,steel,6)

def lettering(text,x,y,z,size,m):
    data=bpy.data.curves.new(text,'FONT')
    data.body=text
    data.align_x='CENTER'
    data.align_y='CENTER'
    data.size=size
    data.materials.append(m)
    obj=bpy.data.objects.new(text,data)
    scene.collection.objects.link(obj)
    obj.location=(x,y,z)
    obj.rotation_euler.x=math.pi/2
    bpy.context.view_layer.update()
    evaluated=obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh=evaluated.to_mesh()
    vertices=[obj.matrix_world@v.co for v in mesh.vertices]
    faces=[tuple(p.vertices) for p in mesh.polygons]
    evaluated.to_mesh_clear()
    bpy.data.objects.remove(obj,do_unlink=True)
    batch=Mesh()
    batch.add(vertices,faces,m)
    return batch

def label(batch,content,x,y,z,size,mat):
    obj=lettering(content,x,y,z,size,mat)
    batch.add(obj.v,obj.f,mat)

import random

blue=material('ServiceBlue',(.034,.215,.46),.49,.16)
mint=material('TouringTeal',(.045,.42,.36),.52,.14)
navy=material('TransportNavy',(.051,.092,.159),.54,.13)
orange=material('MarshalOrange',(.88,.216,.026),.67)
skin=[material('SkinWarm',(.69,.367,.196)),material('SkinBrown',(.40,.205,.108)),
      material('SkinLight',(.86,.56,.323))]
tread=material('Tire',(.023,.026,.029),.86)
fabric=material('UniformNavy',(.035,.068,.131),.85)
lens=material('WindowBlue',(.031,.115,.162),.23,.36)
headlight=material('Headlight',(.86,.91,.91),.29,0,.22)
stone=[material('RockShadow',(.217,.236,.238)),material('RockBase',(.35,.375,.368)),
       material('RockSunlit',(.49,.481,.433)),material('RockMoss',(.19,.30,.09))]

def cube(batch,x,y,z,dx,dy,dz,m):
    batch.box((x,y,z),(dx,dy,dz),m)

def chamfer(batch,yz,size,m):
    """Closed chamfered cab/body with independently tapered cross-sections."""
    verts=[]
    for y,z,w,h in yz:
        hw,hh=w*.5,h*.5
        k=min(size,hh*.40)
        for xx,zz in [(-hw+k,-hh),(hw-k,-hh),(hw,-hh+k),(hw,hh-k),
                      (hw-k,hh),(-hw+k,hh),(-hw,hh-k),(-hw,-hh+k)]:
            verts.append((xx,y,z+zz))
    faces=[tuple(range(8))]
    for i in range(len(yz)-1):
        for j in range(8):
            a=i*8+j
            b=i*8+(j+1)%8
            faces.append((a,a+8,b+8,b))
    faces.append(tuple(range(len(verts)-1,len(verts)-9,-1)))
    batch.add(verts,faces,m)

def wheels(b,axles,half,r,width,dual=False):
    for y in axles:
        for side in (-1,1):
            for inner in ([0,.24] if dual else [0]):
                x=side*(half-inner)
                rings=[(x-side*width/2,r*.82),(x-side*width*.29,r),
                       (x+side*width*.30,r),(x+side*width/2,r*.84)]
                for (a,ra),(c,rc) in zip(rings,rings[1:]):
                    b.tube((a,y,r),(c,y,r),ra,rc,tread,12)
            x=side*(half+width*.505)
            b.tube((x,y,r),(x+side*.019,y,r),r*.58,r*.55,steel,12)
            b.tube((x+side*.017,y,r),(x+side*.039,y,r),r*.18,r*.16,dark,8)

def side_window(batch,sign,x,y0,y1,z0,z1,inset=.11):
    pts=[(sign*x,y0,z0),(sign*x,y1,z0),(sign*(x-inset),y1-.005,z1),
         (sign*(x-inset),y0+.20,z1)]
    batch.add(pts,[(0,1,2,3) if sign==1 else (3,2,1,0)],lens)

def windshield(b,base_y,roof_y,base_z,roof_z,base_w,roof_w):
    b.add([(-base_w*.5,base_y,base_z),(base_w*.5,base_y,base_z),
           (roof_w*.5,roof_y,roof_z),(-roof_w*.5,roof_y,roof_z)],[(0,1,2,3)],lens)
    b.beam((0,base_y-.018,base_z),(0,roof_y-.018,roof_z),.047,dark)

def cab_trim(b,front,back,width,z):
    for sign in (-1,1):
        x=sign*width*.34
        cube(b,x,front-.025,z,.28,.058,.145,headlight)
        cube(b,x,back+.018,z,.195,.041,.16,red)
        b.beam((sign*width*.5,front+.60,z+.67),(sign*width*.62,front+.56,z+.67),.049,dark)
        cube(b,sign*width*.63,front+.56,z+.73,.12,.14,.21,dark)
    cube(b,0,front-.043,z-.17,width*.96,.13,.14,dark)
    cube(b,0,front-.048,z,width*.39,.035,.16,black)
    for dz in (-.043,0,.043):
        cube(b,0,front-.071,z+dz,width*.33,.021,.012,steel)

def service_van():
    b,w=Mesh(),Mesh()
    chamfer(b,[(-2.42,.66,1.72,.61),(-1.72,.88,1.96,.91),(1.84,.85,1.98,.91),(2.46,.77,1.83,.76)],.14,blue)
    chamfer(b,[(-1.89,1.375,1.91,.24),(-1.10,1.57,1.92,1.16),(2.17,1.57,1.92,1.16),(2.37,1.54,1.82,1.01)],.18,white)
    windshield(b,-1.917,-1.237,1.514,2.105,1.54,1.45)
    for side in (-1,1):
        side_window(b,side,.968,-1.67,-.57,1.40,1.98,.002)
        cube(b,.98*side,.46,1.50,.018,1.52,.38,blue)
        cube(b,.994*side,.13,1.50,.013,.29,.087,white)
        cube(b,.994*side,.13,1.50,.013,.083,.29,white)
        cube(b,.982*side,-.44,1.12,.026,.19,.055,dark)
    cube(b,0,-.50,2.186,.97,.25,.142,orange)
    cube(b,0,-.50,2.116,1.01,.28,.043,dark)
    cab_trim(b,-2.42,2.46,1.85,.72)
    wheels(w,(-1.50,1.53),.85,.365,.24)
    return [('Body',b),('Wheels',w)]

def transport():
    b,w=Mesh(),Mesh()
    chamfer(b,[(-5.0,1.09,2.30,1.31),(-4.58,1.17,2.41,1.5),
              (-2.9,1.17,2.43,1.5),(-2.58,1.15,2.36,1.38)],.17,navy)
    chamfer(b,[(-4.87,1.99,2.30,.29),(-4.58,2.31,2.40,1.49),
              (-3.17,2.32,2.40,1.49),(-2.92,2.19,2.30,1.35)],.20,navy)
    windshield(b,-4.909,-4.659,2.143,2.969,1.90,1.81)
    for sign in (-1,1):
        side_window(b,sign,1.212,-4.61,-3.48,2.18,2.86,.002)
        cube(b,sign*1.18,-3.70,.852,.21,.74,.14,steel)
        cube(b,sign*1.18,-3.70,.660,.21,.74,.14,dark)
        cube(b,sign*1.205,-3.68,1.77,.025,.235,.057,steel)
    chamfer(b,[(-2.53,2.39,2.55,2.78),(-2.32,2.39,2.57,2.82),(4.98,2.39,2.57,2.82),
              (5.22,2.39,2.54,2.76)],.13,white)
    cube(b,0,1.09,.708,2.23,8.0,.24,dark)
    for sign in (-1,1):
        cube(b,sign*1.294,1.20,2.47,.022,7.30,.74,navy)
        cube(b,sign*1.309,1.20,2.04,.016,7.30,.112,red)
        for y in (-1.9,-.4,1.1,2.6,4.1):
            cube(b,sign*1.29,y,1.12,.022,.135,.074,orange)
        cube(b,sign*.60,5.232,2.37,1.16,.032,2.45,white)
        b.beam((sign*.34,5.254,1.50),(sign*.34,5.254,3.39),.04,steel)
    cube(b,0,5.247,.94,2.48,.13,.20,dark)
    cab_trim(b,-5.0,5.25,2.23,1.16)
    wheels(w,(-3.88,-1.52,3.44,4.50),1.05,.47,.28,True)
    return [('Body',b),('Wheels',w)]

def tour_cart():
    b,w=Mesh(),Mesh()
    chamfer(b,[(-1.59,.48,1.34,.48),(-1.13,.51,1.45,.54),(1.32,.52,1.46,.50),
              (1.59,.48,1.34,.39)],.115,mint)
    cube(b,0,-.29,.89,1.24,.46,.17,dark)
    cube(b,0,-.025,1.12,1.23,.12,.44,dark)
    cube(b,0,.78,.89,1.28,.51,.17,dark)
    cube(b,0,1.094,1.11,1.28,.12,.43,dark)
    for sign in (-1,1):
        for y in (-1.05,1.15):
            b.beam((sign*.63,y,.61),(sign*.58,y+.09,1.99),.073,steel)
        b.beam((sign*.57,.21,.86),(sign*.57,1.08,.86),.056,steel)
    chamfer(b,[(-1.20,2.03,1.38,.14),(-.97,2.06,1.46,.18),(1.24,2.06,1.46,.18),
              (1.42,2.03,1.38,.13)],.07,white)
    windshield(b,-1.21,-.954,1.12,1.92,1.12,1.09)
    cube(b,0,-1.52,.55,1.18,.12,.12,black)
    for sign in (-1,1):
        cube(b,sign*.46,-1.62,.61,.24,.06,.12,headlight)
    b.tube((-.43,-.83,1.16),(-.43,-.72,1.40),.038,.035,dark)
    b.tube((-.43,-.72,1.40),(-.43,-.725,1.429),.147,.140,dark,10)
    wheels(w,(-.97,1.03),.65,.268,.195)
    return [('Body',b),('Wheels',w)]

def rock_batch(seed,extents,coarse=False):
    rng=random.Random(seed)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1 if coarse else 2)
    proto=bpy.context.object
    a,b,h=extents
    rot=Euler((.18,.34,seed*.54)).to_matrix()
    vertices=[]
    for v in proto.data.vertices:
        p=rot @ v.co
        k=rng.uniform(.83,1.15)
        vertices.append((p.x*a*k/2+.09*p.z,p.y*b*k/2,max(0,(p.z*k+.65)*h*.61)))
    low=min(p[2] for p in vertices)
    vertices=[(x,y,z-low) for x,y,z in vertices]
    faces=[tuple(f.vertices) for f in proto.data.polygons]
    mats=[]
    for f in faces:
        z=sum(vertices[i][2] for i in f)/len(f)
        mats.append(stone[3 if z>h*.69 and rng.random()>.51 else 2 if z>h*.56 else 0 if z<h*.20 else 1])
    bpy.data.objects.remove(proto,do_unlink=True)
    batch=Mesh()
    batch.add(vertices,faces,mats)
    return batch

def pebble_group(seed):
    b=Mesh()
    for i,(x,y) in enumerate([(-.32,-.11),(-.07,.12),(.26,-.16),(.39,.14),(.08,-.25)]):
        a=.16+(i%3)*.075
        p=rock_batch(seed+i,(a,a*.69,a*.43),True)
        b.add([(x+v[0],y+v[1],v[2]) for v in p.v],p.f,
              [p.materials[j] for j in p.ids])
    return [('Stone',b)]

def streetlight(double):
    b,h=Mesh(),Mesh()
    footing(b,0,0,.72,.72)
    base_z=6.65 if double else 5.18
    b.tube((0,0,.27),(0,0,base_z),.095,.051,steel,8)
    cube(b,0,-.08,.83,.115,.065,.275,dark)
    for sign in ((-1,1) if double else (-1,)):
        b.tube((0,0,base_z-.14),(0,sign*.77,base_z+.31),.051,.045,steel)
        b.tube((0,sign*.74,base_z+.30),(0,sign*1.24,base_z+.36),.046,.043,steel)
        cube(h,0,sign*1.29,base_z+.36,.30,.56,.145,dark)
        cube(h,0,sign*1.34,base_z+.272,.237,.41,.046,headlight)
    return [('Pole',b),('LampHeads',h)]

def sign(direction):
    b,p=Mesh(),Mesh()
    footing(b,0,0,.52,.52)
    b.tube((0,0,.265),(0,0,2.47),.056,.044,steel)
    if direction:
        cube(b,0,-.061,2.16,1.58,.12,.72,dark)
        cube(b,0,-.132,2.16,1.52,.027,.66,navy)
        label(p,'PIT ENTRY',-.17,-.149,2.15,.211,white)
        p.add([(.40,-.149,2.34),(.65,-.149,2.16),(.40,-.149,1.98),
              (.40,-.149,2.10),(.28,-.149,2.10),(.28,-.149,2.22),(.40,-.149,2.22)],
              [(6,5,4,3,2,1,0)],white)
    else:
        b.tube((0,-.042,2.21),(0,-.150,2.21),.38,.38,red,24)
        b.tube((0,-.149,2.21),(0,-.162,2.21),.309,.309,white,24)
        label(p,'50',0,-.165,2.225,.392,black)
    return [('Frame',b),('Graphics',p)]

def bin_prop():
    b,l=Mesh(),Mesh()
    b.tube((0,0,0),(0,0,.10),.264,.284,dark,12)
    b.tube((0,0,.08),(0,0,.79),.262,.284,steel,12)
    for i in range(12):
        theta=i*math.tau/12
        x,y=math.cos(theta)*.272,math.sin(theta)*.272
        b.beam((x*.97,y*.97,.12),(x*1.03,y*1.03,.76),.024,dark)
    l.tube((0,0,.778),(0,0,.855),.303,.292,dark,12)
    l.tube((0,0,.855),(0,0,.94),.288,.238,steel,12)
    cube(l,0,-.14,.956,.24,.155,.035,black)
    b.beam((0,-.268,.645),(0,-.298,.645),.086,dark)
    return [('Body',b),('Lid',l)]

def barrier():
    b,d=Mesh(),Mesh()
    for sign in (-1,1):
        x=sign*.96
        cube(b,x,0,.055,.235,.66,.11,dark)
        b.tube((x,0,.085),(x,0,1.18),.043,.043,steel)
    for z in (.29,1.18):
        b.tube((-1.08,0,z),(1.08,0,z),.042,.042,steel)
    for i in range(14):
        x=-.91+i*.14
        b.tube((x,0,.31),(x,0,1.16),.017,.017,steel,5)
    cube(d,0,-.072,.95,1.96,.064,.27,white)
    for i in range(7):
        x=-.93+i*.27
        d.add([(x,-.108,.826),(x+.108,-.108,.826),
               (x+.24,-.108,1.073),(x+.133,-.108,1.073)],[(0,1,2,3)],red)
    return [('Frame',b),('WarningRail',d)]

def worker(role):
    body,gear=Mesh(),Mesh()
    uniform=(fabric,navy,orange)[role]
    vest=(orange,blue,yellow)[role]
    complexion=skin[role]
    lean=(-.07,.04,0)[role]
    for side in (-1,1):
        x=side*(.144 if role==2 else .125)
        y=side*.065 if role==1 else .024
        chamfered=Mesh()
        chamfer(chamfered,[(-.183,.084,.148,.152),(-.10,.093,.157,.174),
                            (.095,.093,.157,.174)],.039,black)
        body.add([(vx+x,vy+y,vz-.006 if vz>.006 else 0) for vx,vy,vz in chamfered.v],chamfered.f,black)
        body.tube((x,y,.135),(x,-.030,.525),.071,.087,uniform,7)
        body.tube((x,-.030,.525),(side*.107+lean,.017,.92),.087,.112,uniform,7)
    body.tube((lean,.02,.855),(lean,.02,1.04),.187,.178,uniform,8)
    body.tube((lean,.02,1.00),(lean*.6,.012,1.36),.177,.218,vest,8)
    body.tube((lean*.6,.012,1.36),(lean*.4,.011,1.445),.218,.116,vest,8)
    body.tube((lean*.4,.011,1.423),(lean*.4,.011,1.493),.068,.065,complexion,8)
    body.tube((lean*.4,0,1.476),(lean*.4,0,1.57),.089,.113,complexion,8)
    body.tube((lean*.4,0,1.57),(lean*.4,0,1.699),.113,.102,complexion,8)
    body.tube((lean*.4,0,1.68),(lean*.4,0,1.736),.117,.108,dark if role==1 else vest,8)
    cube(body,lean*.4,-.055,1.687,.213,.184,.026,dark if role==1 else vest)
    body.tube((lean*.4,-.087,1.576),(lean*.4,-.123,1.57),.026,.018,complexion,5)
    for side in (-1,1):
        shoulder=(lean*.5+side*.197,-.002,1.365)
        if side==1 and role==0:
            elbow=(.28,-.11,1.14)
            wrist=(.256,-.24,1.47)
        elif side==-1 and role==2:
            elbow=(-.335,-.035,1.23)
            wrist=(-.62,-.10,1.37)
        else:
            elbow=(side*.261,.012,1.145)
            wrist=(side*.264,-.04,.945)
        body.tube(shoulder,elbow,.083,.060,uniform,7)
        body.tube(elbow,wrist,.062,.044,uniform,7)
        body.tube(wrist,Vector(wrist)+Vector((0,-.035,-.035)),.048,.039,
                  black if role==1 else complexion,6)
    for z in (1.075,1.13):
        cube(gear,lean*.76,-.148,z,.244,.032,.028,white)
        cube(gear,lean*.76,.174,z,.221,.030,.028,white)
    cube(gear,lean*.73-.03,-.171,1.273,.135,.023,.072,black)
    label(gear,('MARSHAL','CREW','SAFETY')[role],lean*.73-.026,-.185,1.273,.041,white)
    if role==0:
        cube(gear,.255,-.279,1.496,.070,.047,.144,black)
        gear.tube((.267,-.278,1.550),(.267,-.270,1.665),.009,.008,black)
    if role==1:
        cube(gear,-.25,-.06,.82,.21,.105,.153,red)
        gear.beam((-.33,-.05,.90),(-.19,-.05,.90),.033,steel)
    if role==2:
        gear.beam((-.64,-.11,1.33),(-.64,-.11,1.96),.036,steel)
        cube(gear,-.64,-.11,1.91,.32,.069,.26,yellow)
        label(gear,'!',-.64,-.149,1.91,.18,black)
    return [('Figure',body),('Equipment',gear)]

def group(name,parent):
    collection=bpy.data.collections.new(name)
    parent.children.link(collection)
    return collection

items=[
    ('Rocks','NaturalRockSmall',lambda:[('Stone',rock_batch(18,(.87,.76,.64)))],(-6.8,4.7),False),
    ('Rocks','NaturalRockMedium',lambda:[('Stone',rock_batch(82,(1.72,1.20,1.12)))],(-5.25,4.6),False),
    ('Rocks','NaturalRockLarge',lambda:[('Stone',rock_batch(59,(2.70,1.90,1.59)))],(-2.95,4.7),False),
    ('Rocks','GroundPebblesA',lambda:pebble_group(27),(-6.32,2.55),False),
    ('Rocks','GroundPebblesB',lambda:pebble_group(78),(-4.90,2.55),False),
    ('Lighting','PedestrianLight',lambda:streetlight(False),(-.36,4.5),False),
    ('Lighting','TwinArmLight',lambda:streetlight(True),(2.12,4.72),False),
    ('Signage','PitEntrySign',lambda:sign(True),(4.15,4.6),False),
    ('Signage','SpeedLimit50',lambda:sign(False),(6.10,4.62),False),
    ('StreetFurniture','MetalBin',bin_prop,(4.96,2.68),False),
    ('StreetFurniture','TemporaryFence',barrier,(2.13,2.50),False),
    ('Vehicles','ServiceVan',service_van,(-3.80,0),True),
    ('Vehicles','TransportTruck',transport,(0,2.65),True),
    ('Vehicles','TourCart',tour_cart,(3.76,0),True),
    ('Staff','MarshalRadio',lambda:worker(0),(-2.35,-3.4),True),
    ('Staff','PitMechanic',lambda:worker(1),(1.67,-3.45),True),
    ('Staff','SafetySteward',lambda:worker(2),(3.42,-3.53),True),
]
library=group('Alder paddock decoration',scene.collection)
folders={name:group(name,library) for name in dict.fromkeys(item[0] for item in items)}
assets=[]
for category,stem,build,xy,people_view in items:
    name='SM_Decor_'+stem
    module=group(name,folders[category])
    module.asset_mark()
    parent=bpy.data.objects.new(name,None)
    module.objects.link(parent)
    parent.empty_display_size=.15
    parts=[]
    for part,batch in build():
        obj=batch.finish(name+'_'+part,module)
        obj.parent=parent
        obj.data.calc_loop_triangles()
        parts.append(obj)
    assert abs(min(v.co.z for obj in parts for v in obj.data.vertices))<.001,name
    count=sum(len(obj.data.loop_triangles) for obj in parts)
    print('ASSET',name,count,flush=True)
    path=OUT/category/(name+'.fbx')
    path.parent.mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in [parent,*parts]:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=parent
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH','EMPTY'},
        axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
        use_triangles=True,add_leaf_bones=False,bake_anim=False)
    parent.location=(xy[0],xy[1]-(7 if people_view else 0),0)
    assets.append((parent,parts,people_view,xy))
bpy.ops.object.select_all(action='DESELECT')
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.shading.color_type='MATERIAL'
            view.overlay.show_overlays=False
            view.region_3d.view_location=(0,-1,1.8)
            view.region_3d.view_rotation=Euler((1.02,0,.12)).to_quaternion()
            view.region_3d.view_distance=27
            view.region_3d.view_perspective='ORTHO'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Alder_Decor.blend'),compress=True)

stage=group('Preview only',scene.collection)
ground=Mesh()
cube(ground,0,0,-.012,200,200,.023,material('PreviewSlate',(.158,.192,.223)))
ground.finish('Preview backing',stage)
scene.world=bpy.data.worlds.new('Neutral studio')
scene.world.use_nodes=True
bg=scene.world.node_tree.nodes.get('Background')
bg.inputs[0].default_value=(.40,.53,.71,1)
bg.inputs[1].default_value=.61
sun_data=bpy.data.lights.new('Key daylight','SUN')
sun_data.energy=3.2
sun_data.angle=.105
sun=bpy.data.objects.new(sun_data.name,sun_data)
stage.objects.link(sun)
sun.rotation_euler=(.55,-.64,-.42)
cam_data=bpy.data.cameras.new('Preview')
cam_data.type='ORTHO'
cam=bpy.data.objects.new('Preview',cam_data)
stage.objects.link(cam)
scene.camera=cam
scene.render.engine='CYCLES'
scene.cycles.samples=25
scene.cycles.use_denoising=True
scene.render.resolution_x=1750
scene.render.resolution_y=1040
def render(people_view,name,target,offset,scale):
    for parent,parts,is_vehicle_group,xy in assets:
        visible=is_vehicle_group==people_view
        for obj in parts:
            obj.hide_render=not visible
        if visible:
            parent.location=(*xy,0)
            if people_view and parent.name.startswith(('SM_Decor_Service','SM_Decor_Transport','SM_Decor_Tour')):
                parent.rotation_euler.z=-.17 if 'Transport' in parent.name else -.18
    target=Vector(target)
    cam.location=target+Vector(offset)
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=scale
    scene.render.filepath=str(HERE/name)
    bpy.ops.render.render(write_still=True)
render(False,'Decor_Trackside.png',(0,4.1,2.63),(-5,-22,10),18.6)
render(True,'Decor_Vehicles_Staff.png',(0,1.45,1.66),(-11,-17,9.7),16.8)
