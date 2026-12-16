"""Build the track-event prop library and export modular Unity model assets."""
import math
from pathlib import Path

import bpy
from mathutils import Euler, Vector

HERE=Path(__file__).resolve().parent
OUT=HERE.parents[1]/'Assets'/'Model'/'EventFacilities'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'

def material(name,color,rough=.60,metalness=0,emit=0):
    m=bpy.data.materials.new('M_Event_'+name)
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
screen=material('BillboardReplaceable',(.91,.91,.91),.62)
img=bpy.data.images.load(str(OUT/'Signage'/'T_Event_Billboard_Albedo.png'))
img.pack()
node=screen.node_tree.nodes.new('ShaderNodeTexImage')
node.image=img
screen.node_tree.links.new(node.outputs['Color'],screen.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])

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

def digits(batch,value,x,y,z,height,material=amber):
    active={'0':'ab cdef'.replace(' ',''),'1':'bc','2':'abdeg','3':'abcdg',
            '4':'bcfg','5':'acdfg','6':'acdefg','7':'abc','8':'abcdefg','9':'abcdfg'}
    for i,char in enumerate(value):
        cx=x+(i-(len(value)-1)/2)*height*.69
        if char==':':
            for offset in (-.21,.21):
                batch.box((cx,y,z+offset*height),(height*.095,.018,height*.095),material)
            continue
        if char=='.':
            batch.box((cx,y,z-height*.40),(height*.095,.018,height*.095),material)
            continue
        for key,dx,dz,w,h in [('a',0,.43,.42,.075),('b',.24,.225,.07,.34),
                              ('c',.24,-.225,.07,.34),('d',0,-.43,.42,.075),
                              ('e',-.24,-.225,.07,.34),('f',-.24,.225,.07,.34),
                              ('g',0,0,.42,.075)]:
            if key in active.get(char,''):
                batch.box((cx+dx*height,y,z+dz*height),(w*height,.018,h*height),material)

def gantry():
    frame,face,lights=Mesh(),Mesh(),Mesh()
    for sign in (-1,1):
        x=sign*8.55
        footing(frame,x,0,1.62,1.48)
        for y in (-.57,.57):
            frame.beam((x+sign*.51,y,.27),(x+sign*.51,y,7.82),.17,steel)
            frame.beam((x-sign*.45,y,.27),(x-sign*.77,y,7.10),.19,steel)
            for j in range(3):
                z=.55+j*2.04
                frame.beam((x+sign*.49,y,z),(x-sign*.55,y,z+1.95),.109,dark)
                frame.beam((x-sign*.49,y,z),(x+sign*.49,y,z),.105,steel)
        for z in (.6,2.7,4.8,6.9):
            frame.beam((x,-.57,z),(x,.57,z),.12,dark)
    for y in (-.58,.58):
        for z in (6.35,7.78):
            frame.beam((-9.16,y,z),(9.16,y,z),.18,steel)
        for i in range(10):
            a=-9.08+i*1.816
            frame.beam((a,y,6.35),(a+1.816,y,7.78),.094,dark)
    face.box((0,-.70,7.13),(16.76,.24,1.28),asphalt)
    face.box((0,-.834,6.60),(16.48,.028,.081),red)
    label(face,'ALDER  /  START - FINISH',-.88,-.834,7.17,.74,white)
    label(face,'208',6.84,-.835,7.14,.72,white)
    for x in (-1.29,1.29):
        frame.beam((x,-.58,6.35),(x,.58,6.35),.12,steel)
    frame.beam((-1.30,0,6.36),(1.30,0,6.36),.12,dark)
    for index in range(5):
        x=(index-2)*.55
        lights.box((x,0,6.04),(.36,.34,.63),black)
        for z in (5.89,6.13):
            lights.tube((x,-.17,z),(x,-.219,z),.119,.103,dark,10)
            lights.tube((x,-.215,z),(x,-.230,z),.085,.085,signal,10)
    return [('Frame',frame),('Fascia',face),('StartLights',lights)]

def timer():
    b,d=Mesh(),Mesh()
    for x in (-1.66,1.66):
        footing(b,x,0)
        b.box((x,0,.97),(.147,.17,1.45),steel)
        b.beam((x,0,.30),(x,.54,1.21),.093,dark)
    b.box((0,-.11,2.22),(4.52,.40,1.66),dark)
    b.box((0,-.319,2.22),(4.29,.026,1.43),black)
    for i in range(9):
        b.box(((i-4)*.43,.11,2.30),(.13,.16,.91),dark)
    label(d,'RACE TIME',0,-.342,2.66,.27,white)
    digits(d,'01:24.58',0,-.349,2.04,.62)
    return [('Cabinet',b),('Digits',d)]

def pylon():
    b,d=Mesh(),Mesh()
    for x in (-.57,.57):
        for y in (-.46,.46):
            footing(b,x,y,.52,.49)
            b.box((x,y,1.62),(.124,.124,2.72),steel)
    for y in (-.46,.46):
        for z in (.30,1.52):
            b.beam((-.57,y,z),(.57,y,z+1.22),.094,dark)
            b.beam((.57,y,z),(-.57,y,z+1.22),.094,dark)
    b.box((0,0,6.16),(1.88,1.11,6.98),dark)
    b.box((0,-.565,6.15),(1.70,.046,6.77),black)
    b.box((0,-.592,9.04),(1.67,.046,.74),red)
    label(d,'208',0,-.626,9.03,.59,white)
    label(d,'LAP',-.43,-.603,8.18,.317,white)
    digits(d,'18',.405,-.614,8.20,.40)
    for j in range(10):
        z=7.53-j*.46
        b.box((0,-.599,z+.234),(1.65,.021,.016),dark)
        label(d,f'{j+1:02}',-.55,-.611,z,.29,white)
        label(d,('ALD','NOR','VEC','REY','SOL','KAI','MOR','JUN','SEN','RIO')[j],.23,-.610,z,.275,amber)
    b.tube((0,0,9.65),(0,0,9.83),.08,.076,signal,8)
    return [('Cabinet',b),('Digits',d)]

def billboard():
    b,p=Mesh(),Mesh()
    for x in (-3.25,3.25):
        footing(b,x,.33,1.16,1.0)
        for y in (-.05,.70):
            b.box((x,y,2.89),(.15,.17,5.28),steel)
        for z in (.52,2.04,3.56):
            b.beam((x,-.05,z),(x,.70,z+1.39),.09,dark)
    for z in (1.57,5.64):
        b.beam((-4.27,.34,z),(4.27,.34,z),.10,steel)
    for i in range(8):
        x=-4+i
        b.beam((x,.34,1.57),(x+1,.34,5.64),.072,dark)
    b.box((0,-.12,3.61),(8.40,.28,4.24),dark)
    # The whole printable 2:1 front is a named child with a single 0–1 UV island.
    y=-.270
    p.add([(-4.10,y,1.56),(4.10,y,1.56),(4.10,y,5.66),(-4.10,y,5.66)],
          [(0,1,2,3)],screen,[[(0,0),(1,0),(1,1),(0,1)]])
    return [('Frame',b),('ReplaceablePanel',p)]

def direction():
    b,d=Mesh(),Mesh()
    for x in (-.71,.71):
        footing(b,x,0,.50,.50)
        b.tube((x,0,.27),(x,0,2.74),.051,.051,steel)
    b.box((0,-.077,2.25),(2.52,.145,1.00),asphalt)
    b.box((0,-.155,1.81),(2.45,.02,.065),red)
    label(d,'PADDOCK',-.28,-.162,2.27,.34,white)
    d.add([(.70,-.16,2.42),(1.055,-.16,2.26),(.70,-.16,2.10),
           (.70,-.16,2.20),(.48,-.16,2.20),(.48,-.16,2.32),(.70,-.16,2.32)],
          [(6,5,4,3,2,1,0)],white)
    return [('SignFrame',b),('Graphics',d)]

def warning():
    b,d=Mesh(),Mesh()
    footing(b,0,0,.53,.55)
    b.tube((0,0,.27),(0,0,1.97),.054,.047,steel)
    b.box((0,-.071,1.66),(1.20,.122,1.01),dark)
    b.box((0,-.139,1.66),(1.12,.018,.93),yellow)
    label(d,'!',0,-.154,1.81,.51,black)
    label(d,'SLOW',0,-.154,1.46,.275,black)
    return [('SignFrame',b),('Graphics',d)]

def flag(checkered):
    b,f=Mesh(),Mesh()
    footing(b,0,0,.68,.68)
    b.tube((0,0,.27),(0,0,4.80),.071,.027,steel,10)
    b.tube((0,0,4.78),(0,0,4.88),.051,.022,steel)
    b.beam((.07,0,.66),(.07,0,4.72),.013,dark)
    nx,ny=12,6
    verts=[]
    for side in (-1,1):
        for j in range(ny+1):
            for i in range(nx+1):
                u,v=i/nx,j/ny
                verts.append((.065+1.75*u,
                    .146*math.sin(u*8-v*2.7)*u+side*.005,
                    4.66-1.05*v-.18*u+.055*math.sin(u*9)*u))
    stride=nx+1
    off=stride*(ny+1)
    faces=[]; mats=[]
    for j in range(ny):
        for i in range(nx):
            a=j*stride+i
            face=(a,a+1,a+1+stride,a+stride)
            faces.extend((tuple(reversed(face)),tuple(v+off for v in face)))
            m=(black if (i//2+j)%2 else white) if checkered else (white if j==0 or j==5 else red)
            mats.extend((m,m))
    # Sew both grids together along the thin outer hem.
    border=list(range(stride))+[j*stride+nx for j in range(1,ny+1)]
    border+=list(range(off-2,ny*stride-1,-1))+[j*stride for j in range(ny-1,0,-1)]
    faces.extend((a,b,b+off,a+off) for a,b in zip(border,border[1:]+border[:1]))
    mats.extend([white if checkered else red]*len(border))
    f.add(verts,faces,mats)
    return [('Pole',b),('Cloth',f)]

def lightmast():
    mast,head=Mesh(),Mesh()
    footing(mast,0,0,1.40,1.28)
    for a,b,r1,r2 in [(.27,3.3,.165,.139),(3.3,7.1,.139,.098),(7.1,11.7,.098,.071)]:
        mast.tube((0,0,a),(0,0,b),r1,r2,steel,10)
    mast.box((0,.13,.92),(.23,.13,.42),dark)
    for z in (11.17,11.68):
        mast.beam((-1.58,0,z),(1.58,0,z),.11,dark)
    for x in (-1.37,1.37):
        mast.beam((x,0,11.17),(x,0,11.68),.084,steel)
    mast.beam((-1.29,0,11.17),(0,0,10.43),.058,steel)
    mast.beam((1.29,0,11.17),(0,0,10.43),.058,steel)
    for x in (-1.1,-.37,.37,1.1):
        for z in (11.17,11.68):
            q=Euler((math.radians(23),0,0)).to_quaternion()
            p=Vector((x,-.13,z))
            head.box(p,(.53,.34,.34),dark,q)
            head.box(p+q@Vector((0,-.184,0)),(.46,.039,.278),white,q)
            for dx in (-.15,0,.15):
                head.box(p+q@Vector((dx,-.209,0)),(.072,.028,.17),yellow,q)
    return [('Mast',mast),('Floodlights',head)]

def camera_mount():
    b,h=Mesh(),Mesh()
    footing(b,0,.12,.79,.72)
    b.tube((0,.12,.27),(0,.12,4.18),.091,.069,steel)
    b.box((0,.198,1.01),(.25,.18,.43),dark)
    b.beam((0,.12,3.98),(0,-.53,3.98),.10,steel)
    b.beam((0,.12,3.57),(0,-.47,3.98),.056,steel)
    h.tube((0,-.48,3.96),(0,-.48,4.23),.094,.070,dark)
    angle=Euler((math.radians(12),0,math.radians(-16))).to_quaternion()
    p=Vector((0,-.48,4.34))
    h.box(p,(.35,.62,.29),white,angle)
    h.box(p+angle@Vector((0,-.06,.159)),(.40,.70,.034),dark,angle)
    h.tube(p+angle@Vector((0,-.312,0)),p+angle@Vector((0,-.412,0)),.112,.098,dark,10)
    h.tube(p+angle@Vector((0,-.411,0)),p+angle@Vector((0,-.420,0)),.075,.075,glass,10)
    return [('Pole',b),('CameraHead',h)]

def collection(name,parent):
    group=bpy.data.collections.new(name)
    parent.children.link(group)
    return group

models=collection('Alder event facilities',scene.collection)
items=[
    ('Timing','StartFinishGantry',gantry,(0,7)),
    ('Timing','ElectronicTimer',timer,(-5,-5.0)),
    ('Timing','LapTimingPylon',pylon,(14.1,5.1)),
    ('Signage','TrackBillboard',billboard,(-17.0,3.5)),
    ('Signage','DirectionSign',direction,(2,-7.2)),
    ('Signage','SafetySign',warning,(7,-7.5)),
    ('Flags','CheckeredFlag',lambda:flag(True),(11,-3.5)),
    ('Flags','AlderFlag',lambda:flag(False),(15,-3.0)),
    ('Lighting','FloodlightMast',lightmast,(-13.4,9.2)),
    ('Broadcast','TrackCameraMount',camera_mount,(-12.0,-5.0)),
]
groups={key:collection(key,models) for key in dict.fromkeys(item[0] for item in items)}
assets=[]
for category,stem,design,location in items:
    name='SM_Event_'+stem
    c=collection(name,groups[category])
    c.asset_mark()
    parent=bpy.data.objects.new(name,None)
    c.objects.link(parent)
    parent.empty_display_size=.35
    parts=[]
    for suffix,batch in design():
        obj=batch.finish(name+'_'+suffix,c)
        obj.parent=parent
        parts.append(obj)
    assert min(v.co.z for obj in parts for v in obj.data.vertices)>=-.00001,name
    bpy.ops.object.select_all(action='DESELECT')
    for obj in [parent,*parts]:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=parent
    target=OUT/category/(name+'.fbx')
    target.parent.mkdir(parents=True,exist_ok=True)
    is_billboard=stem=='TrackBillboard'
    bpy.ops.export_scene.fbx(filepath=str(target),use_selection=True,object_types={'MESH','EMPTY'},
        axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
        use_triangles=True,add_leaf_bones=False,bake_anim=False,
        path_mode='COPY' if is_billboard else 'AUTO',embed_textures=is_billboard)
    parent.location=(*location,0)
    assets.append((stem,parent,parts))
bpy.ops.object.select_all(action='DESELECT')
for s in bpy.data.screens:
    for area in s.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.shading.color_type='MATERIAL'
            view.overlay.show_overlays=False
            view.region_3d.view_location=(0,1,4)
            view.region_3d.view_rotation=Euler((1.07,0,-.10)).to_quaternion()
            view.region_3d.view_distance=51
            view.region_3d.view_perspective='ORTHO'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Alder_EventFacilities.blend'),compress=True)

stage=collection('Preview staging',scene.collection)
floor=material('PreviewGround',(.17,.208,.242),.88)
b=Mesh()
b.box((0,0,-.012),(240,240,.023),floor)
b.finish('Preview floor',stage)
world=bpy.data.worlds.new('Soft cool fill')
world.use_nodes=True
bg=world.node_tree.nodes.get('Background')
bg.inputs[0].default_value=(.42,.53,.68,1)
bg.inputs[1].default_value=.63
scene.world=world
data=bpy.data.lights.new('Warm key','SUN')
data.energy=3.0
data.angle=.11
sun=bpy.data.objects.new(data.name,data)
stage.objects.link(sun)
sun.rotation_euler=(.59,-.74,-.44)
cam_data=bpy.data.cameras.new('Event asset gallery')
cam_data.type='ORTHO'
cam=bpy.data.objects.new(cam_data.name,cam_data)
stage.objects.link(cam)
scene.camera=cam
scene.render.engine='CYCLES'
scene.cycles.samples=25
scene.cycles.use_denoising=True
scene.render.resolution_x=1820
scene.render.resolution_y=1100
def render(name,target,offset,scale):
    target=Vector(target)
    cam.location=target+Vector(offset)
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=scale
    scene.render.filepath=str(HERE/name)
    bpy.ops.render.render(write_still=True)
render('Event_Facilities_Overview.png',(-1,1.2,4.3),(-7.5,-38,19),43.8)
for stem,parent,parts in assets:
    for obj in parts:
        obj.hide_render=stem not in ('StartFinishGantry','LapTimingPylon')
    if stem=='LapTimingPylon':
        parent.location=(11.9,7.6,0)
render('Event_Timing_Detail.png',(1.05,7,4.45),(-6,-29,10),29)
