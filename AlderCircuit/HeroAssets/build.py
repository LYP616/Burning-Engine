import bpy, math, random
from mathutils import Vector
from pathlib import Path
from math import sin,cos,pi
random.seed(208)
out=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
def group(name):
    c=bpy.data.collections.new(name);s.collection.children.link(c);return c
hotel=group("01 • Paddock club");tower=group("02 • Timing pylon");garden=group("03 • Landscaping");stage=group("04 • Presentation")
active=hotel
def mat(name,rgb,rough=.48,metal=0):
    m=bpy.data.materials.new(name);m.diffuse_color=(*rgb,1);m.use_nodes=True
    b=m.node_tree.nodes.get("Principled BSDF");b.inputs["Base Color"].default_value=(*rgb,1);b.inputs["Roughness"].default_value=rough;b.inputs["Metallic"].default_value=metal;return m
iv=mat("Ivory limewash",(.91,.83,.65));white=mat("Warm white enamel",(.94,.93,.87));red=mat("Vermilion folded steel",(.68,.027,.023),.32,.18);rim=mat("Copper red flashing",(.91,.12,.035),.35,.24);blue=mat("Smoked teal glazing",(.032,.15,.19),.16,.55);dark=mat("Graphite powdercoat",(.019,.027,.039),.38,.32);steel=mat("Brushed aluminium",(.47,.54,.55),.32,.72);black=mat("LED matrix",(.009,.013,.021),.42);hot=mat("Signal red",(.92,.008,.019));gold=mat("Signal amber",(.99,.56,.024));stone=mat("Honey limestone",(.65,.51,.34));grass=mat("Trimmed turf",(.22,.38,.038));tarmac=mat("Fine asphalt",(.065,.071,.081));leaf=mat("Boxwood",(.10,.29,.035));petal=mat("Azalea",(.91,.12,.32))
def link(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    active.objects.link(o)
def mesh(name,verts,faces,m,bev=0):
    d=bpy.data.meshes.new(name);d.from_pydata(verts,[],faces);d.update();o=bpy.data.objects.new(name,d);active.objects.link(o);d.materials.append(m)
    if bev:
        a=o.modifiers.new('Machined edge','BEVEL');a.width=bev;a.segments=3
        o.modifiers.new('Face normals','WEIGHTED_NORMAL')
    return o
def box(name,p,dim,m,b=.025):
    x,y,z=[v/2 for v in dim]
    vs=[(i,j,k) for k in (-z,z) for i,j in [(-x,-y),(x,-y),(x,y),(-x,y)]]
    o=mesh(name,vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,b);o.location=p;return o
def bar(name,a,b,w,m):
    v=Vector(b)-Vector(a);o=box(name,(Vector(a)+Vector(b))/2,(w,w,v.length),m,.009);o.rotation_euler=v.to_track_quat('Z','Y').to_euler()
def label(txt,p,size,m,side=0):
    d=bpy.data.curves.new(txt,'FONT');d.body=txt;d.align_x='CENTER';d.align_y='CENTER';d.size=size;d.extrude=.006
    o=bpy.data.objects.new(txt,d);active.objects.link(o);o.location=p;o.rotation_euler=(pi/2,0,side);d.materials.append(m)
def roof(name,x,y,z,l,w,h,body=red):
    # Hipped roof, raised ridge and four folded hip caps
    corners=[(x+a*l/2,y+b*w/2,z) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    ends=[(x+a*(l-w*.64)/2,y,z+h) for a in (-1,1)]
    mesh(name,corners+ends,[(0,1,5,4),(1,2,5),(2,3,4,5),(3,0,4),(3,2,1,0)],body)
    for i,j in enumerate([0,1,1,0]):bar("Hip flashing",corners[i],ends[j],.094,rim)
    bar("Ridge cap",*ends,.14,rim)
    for i in range(4):bar("Eave fascia",corners[i],corners[(i+1)%4],.17,white)
    for n in range(1,int(l/.76)):
        xx=x-l/2+n*.76
        t=min(1,(l/2-abs(xx-x))/(w*.32))
        for sign in (-1,1):bar("Standing seam",(xx,y+sign*w/2,z+.025),(xx,y+sign*w/2*(1-t),z+h*t+.025),.029,rim)
def win(x,y,z,w,h,side=False):
    for name,d,off,m in [('Stone surround',0,0,white),('Deep reveal',.21,.055,dark),('Glazing',.33,.10,blue)]:
        dims=(w-d,.14,h-d);p=(x,y-off,z)
        if side:dims=(.14,w-d,h-d);p=(x-off,y,z)
        box(name,p,dims,m)
    if side:box("Sash",(x-.17,y,z),(.07,.055,h-.25),white)
    else:box("Sash",(x,y-.17,z),(.055,.07,h-.25),white)
box("Club foundation",(0,0,.28),(27,9.3,.56),stone,.12)
box("Clubhouse • three storeys",(0,.6,4.92),(26,7.65,8.9),iv,.10)
for level in range(3):
    z=.55+level*2.95
    for xx in range(-11,12,3):win(xx,-3.27,z+1.34,1.73,2.18)
    for yy in (-1.4,1.9):win(-13.06,yy,z+1.45,1.42,1.85,True)
    if level:
        box("Balcony cornice",(0,-4.37,z),(26.7,2.44,.36),white,.07)
        box("Sandstone deck",(0,-4.37,z+.195),(26.42,2.32,.09),stone)
        for xx in range(-13,14):
            bar("Balustrade spindle",(xx,-5.48,z+.21),(xx,-5.48,z+1.18),.061,white)
        for dz in (.51,.83,1.18):box("Balcony rail",(0,-5.48,z+dz),(26.35,.105,.09),white)
        for xx in (-13,13):box("Return rail",(xx,-4.36,z+1.18),(.11,2.25,.10),white)
    for xx in (-12.8,-8.6,-4.3,0,4.3,8.6,12.8):
        box("Veranda pier",(xx,-5.18,z+1.48),(.30,.33,2.95),white)
box("Roof soffit",(0,-.41,9.46),(27.2,10.45,.25),white)
roof("Main hipped roof",0,-.40,9.60,27.6,10.82,3.64)
for x in (-8,0,8):
    box("Dormer cheeks",(x,-3.24,10.69),(3.12,2.85,2.15),iv)
    win(x,-4.72,10.87,1.76,1.48)
    roof("Dormer cap",x,-3.30,11.8,3.84,3.53,1.18)
label("P A D D O C K    C L U B",(0,-5.65,3.49),.30,dark)
# Spectators are linked sculpted pieces with independently varied clothing.
palette=[hot,gold,mat("Cobalt",(.013,.16,.69)),white,mat("Ochre",(.92,.27,.025))]
skin=[mat("Portrait "+str(i),c) for i,c in enumerate([(.79,.45,.25),(.42,.21,.12),(.94,.66,.42)])]
cache={}
def orb(name,p,scale,m):
    key=m.name
    if key not in cache:
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2);o=bpy.context.object;link(o);cache[key]=o.data;o.data.materials.append(m)
        for f in o.data.polygons:f.use_smooth=True
    else:o=bpy.data.objects.new(name,cache[key]);active.objects.link(o)
    o.name=name;o.location=p;o.scale=scale;return o
for z in (3.76,6.71):
    for k in range(24):
        x=-12.6+1.07*k+random.uniform(-.21,.21);y=random.uniform(-5,-4.37);shirt=random.choice(palette)
        orb("Spectator jacket",(x,y,z+.83),(.24,.16,.38),shirt)
        orb("Spectator head",(x,y,z+1.32),(.145,.138,.18),random.choice(skin))
        orb("Cap",(x,y-.025,z+1.46),(.158,.175,.073),random.choice(palette))
        for dx in (-.115,.115):bar("Trouser leg",(x+dx,y,z+.05),(x+dx,y,z+.71),.14,dark)
active=tower
tx,ty=-21,1
def tb(name,x,y,z,l,w,h,m,b=.035):return box(name,(tx+x,ty+y,z),(l,w,h),m,b)
for x in (-1.88,1.88):
    for y in (-1.47,1.47):
        tb("Anchor footing",x,y,.23,.84,.84,.46,stone);tb("Base plate",x,y,.50,.62,.62,.08,steel)
        tb("Steel upright",x,y,3.15,.22,.22,5.36,dark)
for y in (-1.47,1.47):
    for x in (-1.88,1.88):bar("Lattice diagonal",(tx+x,ty+y,.58),(tx-x,ty+y,5.62),.15,dark)
for x in (-1.88,1.88):
    for y in (-1.47,1.47):bar("End bracing",(tx+x,ty+y,.58),(tx+x,ty-y,5.62),.15,dark)
tb("Pylon shell",0,0,13.63,4.7,3.65,16.3,dark,.12)
def logo(x,y,z,scale):
    for shape in [[(-1.65,-.34),(-.94,.34),(.48,.34),(.17,.04),(-.83,.04),(-1.21,-.34)],[(-1.02,-.34),(-.75,-.08),(.17,-.08),(-.10,-.34)],[(.17,-.34),(.84,.34),(1.59,.34),(.91,-.34)]]:
        mesh("Scarlet speed mark",[(x+a*scale,y,z+b*scale) for a,b in shape],[(0,1,2,3)] if len(shape)==4 else [tuple(range(len(shape)))],hot)
for i in range(10):
    z=6.20+i*.91
    tb("Removable display module",0,-1.85,z,4.40,.12,.84,black)
    label(str(10-i),(tx-.96,ty-1.94,z),.78,white)
    for dx in (-2.07,2.07):tb("Captive screw",dx,-1.927,z,.065,.035,.065,steel)
tb("Lap display",0,-1.86,15.8,4.40,.14,1.70,black);label("LAP",(tx-.75,ty-1.96,15.8),.89,white);label("0",(tx+1.30,ty-1.96,15.8),.96,gold)
tb("Identity panel",0,-1.85,19.11,4.43,.14,4.36,black)
logo(tx,ty-1.95,20.0,1.06);label("208",(tx,ty-1.96,18.21),1.52,white)
tb("Crown flashing",0,0,21.84,4.84,3.78,.18,steel)
label("208",(tx-2.37,ty,19.40),1.42,white,-pi/2)
top=label
for shape in [[(-1.7,-.42),(-.85,.42),(.43,.42),(.13,.12),(-.73,.12),(-1.25,-.42)],[(0,-.42),(.84,.42),(1.63,.42),(.79,-.42)]]:
    mesh("Crown insignia",[(tx+a,ty+b,21.941) for a,b in shape],[tuple(range(len(shape)))],hot)
active=garden
box("Club terrace",(-3,-.3,.02),(38,14,.22),stone,.14)
for xx,yy in [(-15,-4),(-16,4),(12,-6.6),(-23,-2.7),(-21,-2.8),(-19,-2.8)]:
    box("Planter",(xx,yy,.28),(1.94,1.13,.48),iv,.12)
    for j in range(17):
        x=xx+random.uniform(-.80,.80);y=yy+random.uniform(-.41,.41);z=random.uniform(.56,.82)
        orb("Shrub",(x,y,z),(.36,.31,.31),leaf)
        if j%2:orb("Blossom",(x,y,z+.24),(.16,.14,.13),petal)
active=stage
box("Lawn",(-3,0,-.42),(360,360,.60),grass)
box("Paddock lane",(-3,-12,-.093),(360,9,.04),tarmac)
for yy in (-7.8,-16.2):box("Edge stripe",(0,yy,-.061),(360,.12,.02),white)
for c in [tower,hotel]:c.asset_mark()
s.world=bpy.data.worlds.new("Daylight");s.world.use_nodes=True;s.world.node_tree.nodes['Background'].inputs[0].default_value=(.65,.76,.95,1);s.world.node_tree.nodes['Background'].inputs[1].default_value=.50
bpy.ops.object.light_add(type='SUN');sun=bpy.context.object;sun.data.energy=4;sun.data.angle=.07;sun.rotation_euler=(.55,-.55,-.35)
bpy.ops.object.camera_add();cam=bpy.context.object;s.camera=cam;aim=Vector((-4,0,8.6));cam.location=aim+Vector((-36,-60,32));cam.rotation_euler=(aim-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=47
s.render.engine='CYCLES';s.cycles.samples=36;s.cycles.use_denoising=True;s.render.resolution_x=1560;s.render.resolution_y=1000;s.render.resolution_percentage=100
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.overlay.show_overlays=False;area.spaces.active.shading.color_type='MATERIAL'
s.render.filepath="//Paddock_208.png";bpy.ops.wm.save_as_mainfile(filepath=str(out/"Paddock_208.blend"),compress=True);bpy.ops.render.render(write_still=True)
