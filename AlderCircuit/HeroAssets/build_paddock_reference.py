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

from mathutils import Matrix

def place(collection, x, y, angle=0):
    transform=Matrix.Translation((x,y,0)) @ Matrix.Rotation(angle,4,'Z')
    bpy.context.view_layer.update()
    for obj in collection.objects:
        obj.matrix_world=transform @ obj.matrix_world

# Balcony planter boxes, downpipes, facade accents and roof vents.
active=hotel
for xx in (-12.65,-4.3,4.3,12.65):
    box("Copper downpipe",(xx,-3.43,4.92),(.08,.093,8.78),rim)
for xx in (-9.7,-3.4,3.4,9.7):
    for z in (3.73,6.68):
        box("Balcony flower box",(xx,-5.54,z+.63),(.82,.26,.24),stone)
        for j in range(4):
            orb("Geranium leaves",(xx-.28+j*.18,-5.58,z+.79),(.16,.14,.11),leaf)
            orb("Geranium flowers",(xx-.28+j*.18,-5.61,z+.90),(.12,.11,.083),petal)
for xx in (-5.3,8.8):
    box("Chimney",(xx,.30,13.25),(.52,.53,1.00),iv)
    box("Chimney cap",(xx,.30,13.79),(.65,.64,.14),rim)
place(hotel,-19,6,.75)
place(tower,-10,-3)
for obj in tower.objects:
    if obj.name.startswith("Crown flashing"):
        obj.data.materials[0]=dark

active=group("03 • 208 start gantry")
gantry=active
gx,gy=11,-7.5
for x in (-4.6,26.6):
    box("Concrete pedestal",(x,gy,.4),(1.48,1.55,.80),iv,.08)
    for dx in (-.54,.54):
        for dy in (-.53,.53):
            bar("Square tower chord",(x+dx,gy+dy,.76),(x+dx,gy+dy,8.12),.12,steel)
    for z in (1,3,5,7):
        for y in (gy-.53,gy+.53):
            bar("Tower cross member",(x-.54,y,z),(x+.54,y,z),.085,steel)
            bar("Tower diagonal",(x-.54,y,z),(x+.54,y,min(z+2,8.12)),.075,steel)
    for i in range(7):
        box("Impact bumper course",(x,gy-.86,.20+i*.22),(1.25,.24,.18),white if i%2 else red)
box("Bridge deck",(gx,gy,6.01),(32.3,1.92,.31),steel)
for y in (gy-.82,gy+.82):
    for z in (6.15,8.10):bar("Bridge chord",(-5,y,z),(27,y,z),.13,steel)
    for i in range(16):
        x=-5+i*2
        bar("Truss web",(x,y,6.15),(x+2,y,8.10),.086,steel)
        bar("Truss vertical",(x,y,6.15),(x,y,8.10),.084,steel)
box("208 sign backing",(gx,gy-1,7.03),(30.6,.34,2.05),dark,.063)
box("208 inset panel",(gx,gy-1.186,7.03),(30.33,.05,1.80),black,.024)
logo(gx-2.3,gy-1.221,7.05,1.43);label("208",(gx+2.62,gy-1.224,7.03),1.78,white)

def service(name,x,y,l,w,h,roofmat):
    global active
    active=group(name)
    box("Footing",(x,y,.14),(l+.25,w+.25,.27),stone,.06)
    box("Stuccowork",(x,y,h/2+.15),(l,w,h),iv,.08)
    roof("Hipped roof",x,y,h+.22,l+.7,w+.65,w*.26,roofmat)
    for dx in (-l*.29,l*.24):
        win(x+dx,y-w/2-.04,h*.57,l*.23,h*.47)
    box("Door lining",(x,y-w/2-.08,h*.40),(.94,.22,h*.74),white)
    box("Door leaf",(x,y-w/2-.202,h*.39),(.78,.10,h*.67),blue)
    box("Door pull",(x+.23,y-w/2-.267,h*.36),(.04,.036,.15),steel)
    for xx in (x-l*.46,x+l*.46):
        box("Corner rain leader",(xx,y-w/2-.10,h*.50),(.085,.085,h),steel)
    active.asset_mark()

service("04 • Red-roof race office",-3.4,18.5,7.0,5.5,3.55,red)
service("05 • White service building",-5.8,31,10.0,6.4,3.65,white)
service("06 • Red-roof marshal kiosk",30,16,4.55,4.3,3.0,red)

def canopy(name,x,y,l,w,canvas):
    global active
    active=group(name)
    h=2.8
    roof("Tensioned canopy",x,y,h,l,w,w*.42,canvas)
    for dx in (-l*.46,l*.46):
        for dy in (-w*.46,w*.46):
            box("Canopy foot",(x+dx,y+dy,.12),(.37,.37,.24),steel)
            bar("Telescoping post",(x+dx,y+dy,.22),(x+dx,y+dy,h),.10,steel)
        box("Canvas sidewall",(x+dx,y,1.65),(.065,w,.23+h-.74),canvas)
    box("Rear canvas",(x,y+w/2,1.58),(l,.07,2.50),canvas)
    box("Front valance",(x,y-w/2,h-.15),(l,.12,.34),canvas)
    active.asset_mark()

canopy("07 • Blue team shelter",8.5,24,8.2,5.9,palette[2])
canopy("08 • White team shelter A",24.6,26.5,3.9,6.3,white)
canopy("09 • White team shelter B",29.0,26.5,3.9,6.3,white)
active=group("10 • Pit wall and barrier")
pit=active
for i in range(15):
    x=-4.55+i*2.04
    box("Segmented pit wall",(x,14,.54),(2.00,.55,1.08),iv,.045)
    box("Dark pit wall base",(x,14, .16),(2.,.59,.26),dark,.026)
    bar("Fence upright",(x-.96,14,1.02),(x-.96,14,2.22),.078,steel)
for z in (1.24,1.50,1.76,2.02,2.22):
    bar("Pit fence rail",(-5.54,14,z),(25.12,14,z),.035,steel)
for z in (.38,.54,.70):
    for i in range(13):
        box("Red and white barrier blocks",(-18.8+i*.72,15.2,z),(.70,.44,.15),red if i%2 else white)
for c in (tower,hotel,gantry,pit):c.asset_mark()
for m in (iv,red,stone,white,tarmac):
    nodes=m.node_tree.nodes
    links=m.node_tree.links
    coords=nodes.new('ShaderNodeTexCoord')
    noise=nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value=34 if m==red else 47
    links.new(coords.outputs['Object'],noise.inputs['Vector'])
    bump=nodes.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value=.25
    bump.inputs['Distance'].default_value=.028 if m==tarmac else .009
    links.new(noise.outputs['Fac'],bump.inputs['Height'])
    links.new(bump.outputs['Normal'],nodes.get('Principled BSDF').inputs['Normal'])

active=garden
for x,y in [(-33,-5),(-28,-4),(-29,1),(-23,-3),(-17,1),(-12,8),(-10,14),(33,18)]:
    box("Sandstone planter",(x,y,.21),(1.52,1.1,.36),iv,.10)
    for j in range(19):
        px=x+random.uniform(-.6,.6);py=y+random.uniform(-.4,.4);z=random.uniform(.39,.69)
        orb("Azalea foliage",(px,py,z),(.28,.24,.25),leaf)
        if j%2:orb("Pink flower head",(px,py,z+.17),(.14,.13,.115),petal)
active=stage
box("Lawn",(-3,0,-.40),(180,150,.55),grass)
box("Paddock apron",(11,10,-.10),(47,52,.19),tarmac)
box("Club forecourt",(-20,0,-.105),(24,16,.18),stone,.12)
box("Main straight",(0,-20,-.096),(93,12,.18),tarmac)
for z in (-16.7,-16.25):
    box("Pit exit double yellow",(0,z,.004),(91,.105,.016),gold)
for y in (-11,-4.2,2.6,9.4):
    for x in range(-3,28,4):
        box("Grid bracket",(x,y,.007),(2.5,.07,.016),white)
        for dx in (-1.22,1.22):
            box("Grid return",(x+dx,y+.42,.007),(.07,.83,.016),white)
for y in range(-12,20,2):
    box("Pit lane dash",(32,y,.007),(.11,1,.015),white)

active=group("11 • Service vehicles")
vehicles=active
van_blue=mat("Service van blue",(.026,.19,.48),.36,.24)
tyre=mat("Tyre rubber",(.021,.018,.017),.83)
def van(name,x,y,body,cargo):
    box(name+" chassis",(x,y,.69),(1.83,4.55,.55),dark,.15)
    box(name+" cab",(x,y-1.34,1.42),(1.85,1.89,1.39),body,.19)
    box(name+" windscreen",(x,y-2.20,1.75),(1.59,.16,.54),blue,.10)
    for side in (-1,1):
        box(name+" side glass",(x+side*.93,y-1.28,1.74),(.065,.74,.47),blue,.07)
        box(name+" mirror",(x+side*1.06,y-1.80,1.59),(.21,.18,.16),dark,.037)
        for offset in (-1.35,1.35):
            orb(name+" tyre",(x+side*.89,y+offset,.49),(.25,.43,.43),tyre)
            orb(name+" hub",(x+side*1.12,y+offset,.49),(.035,.22,.22),steel)
        box(name+" headlamp",(x+side*.63,y-2.295,1.12),(.33,.072,.22),white,.028)
    box(name+" cargo box",(x,y+.59,1.52),(1.95,2.94,1.65),cargo,.075)
    box(name+" front bumper",(x,y-2.27,.81),(1.80,.23,.19),dark,.08)
for name,x,y,body,cargo in [
    ("White transporter",2.6,30,white,white),
    ("Blue support van",1.4,19.4,van_blue,white),
    ("Yellow recovery van",19.2,27,gold,gold)]:
    van(name,x,y,body,cargo)
vehicles.asset_mark()
active=stage
for x in (0.15,4.5,17.3,21.15):
    for y in (20.1,28.6):
        box("Service bay stripe",(x,y,.006),(.11,4.4,.018),gold,.005)
for j in range(25):
    box("Pit apron red-white line",(-5.0+j*1.25,10.9,.006),(1.25,.14,.015),red if j%2 else white,.003)

s.unit_settings.system='METRIC'
s.world=bpy.data.worlds.new('Daylight')
s.world.use_nodes=True
bg=s.world.node_tree.nodes.get('Background')
bg.inputs[0].default_value=(.59,.72,.91,1)
bg.inputs[1].default_value=.44
bpy.ops.object.light_add(type='SUN')
sun=bpy.context.object
link(sun)
sun.data.energy=4.1
sun.data.angle=.061
sun.rotation_euler=(.46,-.70,-.22)
def camera(name,aim,delta,scale):
    bpy.ops.object.camera_add()
    obj=bpy.context.object
    link(obj)
    obj.name=name
    aim=Vector(aim)
    obj.location=aim+Vector(delta)
    obj.rotation_euler=(aim-obj.location).to_track_quat('-Z','Y').to_euler()
    obj.data.type='ORTHO'
    obj.data.ortho_scale=scale
    return obj
s.camera=camera("Paddock • reference composition",(0,8,4),(-2,-85,66),78)
detail=camera("Club and tower • detail",(-22,6,8.8),(-17,-64,34),45)
s.render.engine='CYCLES'
s.cycles.samples=36
s.cycles.use_denoising=True
s.render.resolution_x=1800
s.render.resolution_y=1010
s.render.resolution_percentage=100
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.overlay.show_overlays=False
            area.spaces.active.shading.color_type='MATERIAL'
for obj in bpy.context.selected_objects:
    obj.select_set(False)
bpy.context.preferences.filepaths.save_version=0
s.render.filepath="//Paddock_Reference.png"
bpy.ops.wm.save_as_mainfile(filepath=str(out/"Paddock_Reference.blend"),compress=True)
bpy.ops.render.render(write_still=True)
s.camera=detail
s.render.filepath="//Paddock_Club_Detail.png"
bpy.ops.render.render(write_still=True)
