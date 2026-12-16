"""Build the modular roadside collection and its standalone Unity FBX files."""
import math
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
OUTPUT = HERE.parents[1] / 'Assets' / 'Model' / 'Roadside'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'

def material(name, color, roughness, metal=0):
    result = bpy.data.materials.new(name)
    result.diffuse_color = (*color, 1)
    result.use_nodes = True
    bsdf = result.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (*color, 1)
    bsdf.inputs['Roughness'].default_value = roughness
    bsdf.inputs['Metallic'].default_value = metal
    return result

red = material('M_Roadside_KerbRed', (.71,.025,.023), .76)
white = material('M_Roadside_KerbWhite', (.87,.86,.79), .75)
concrete = material('M_Roadside_Concrete', (.32,.32,.30), .91)
steel = material('M_Roadside_GalvanizedSteel', (.48,.54,.59), .31, .74)
zinc = material('M_Roadside_ZincDark', (.21,.27,.31), .46, .68)
wire = material('M_Roadside_BlackSteel', (.022,.031,.038), .55, .46)
rubber = material('M_Roadside_TireRubber', (.026,.029,.032), .87)
sidewall = material('M_Roadside_TireSidewall', (.044,.046,.050), .75)
reflector = material('M_Roadside_AmberReflector', (.92,.41,.045), .28)

class PathSection:
    def __init__(self, length, radius=0, degrees=0):
        self.radius = radius
        self.angle = math.radians(degrees)
        self.length = abs(self.angle)*radius if radius else length

    def point(self, station, lateral=0, height=0):
        if not self.radius:
            return Vector((station,lateral,height))
        bend = math.copysign(1,self.angle)
        angle = bend*station/self.radius
        return Vector(((bend*self.radius-lateral)*math.sin(angle),
                       bend*self.radius*(1-math.cos(angle))+lateral*math.cos(angle),
                       height))

class Builder:
    def __init__(self, path):
        self.path = path
        self.vertices, self.faces, self.materials, self.indices, self.smooth = [], [], [], [], []

    def add(self, points, polygons, material, smooth=False):
        start = len(self.vertices)
        self.vertices.extend(points)
        if material not in self.materials:
            self.materials.append(material)
        for poly in polygons:
            self.faces.append(tuple(start+i for i in poly))
            self.indices.append(self.materials.index(material))
            self.smooth.append(smooth)

    def extrusion(self, stations, profile, materials, smooth=False):
        """Sweep a closed lateral/vertical section with optional per-span colors."""
        if sum(y0*z1-y1*z0 for (y0,z0),(y1,z1) in zip(profile,profile[1:]+profile[:1])) < 0:
            profile = list(reversed(profile))
        n = len(profile)
        start = len(self.vertices)
        self.vertices.extend(self.path.point(s,y,z) for s in stations for y,z in profile)
        material_list = materials if isinstance(materials,list) else [materials]*(len(stations)-1)
        for material in dict.fromkeys(material_list):
            if material not in self.materials:
                self.materials.append(material)
        for i,material in enumerate(material_list):
            for k in range(n):
                a, b = start+i*n+k, start+i*n+(k+1)%n
                self.faces.append((a,b,b+n,a+n))
                self.indices.append(self.materials.index(material))
                self.smooth.append(smooth)
        end = start+(len(stations)-1)*n
        self.faces.extend([tuple(range(start+n-1,start-1,-1)),tuple(range(end,end+n))])
        self.indices.extend([self.materials.index(material_list[0]),self.materials.index(material_list[-1])])
        self.smooth.extend((False,False))

    def block(self, s, y, z, length, width, height, material):
        a,b = y-width/2,y+width/2
        lo,hi = z-height/2,z+height/2
        self.extrusion([s-length/2,s+length/2],[(a,lo),(b,lo),(b,hi),(a,hi)],material)

    def finish(self, name, group, asset=False):
        data = bpy.data.meshes.new(name)
        data.from_pydata(self.vertices,[],self.faces)
        data.update()
        obj = bpy.data.objects.new(name,data)
        group.objects.link(obj)
        for mat in self.materials:
            data.materials.append(mat)
        for poly, index, smooth in zip(data.polygons,self.indices,self.smooth):
            poly.material_index = index
            poly.use_smooth = smooth
        if asset:
            obj.asset_mark()
        return obj

def stations(section, max_step=.38):
    count = max(1,math.ceil(section.length/max_step))
    return [section.length*i/count for i in range(count+1)]

def intervals(section, max_step):
    sequence = stations(section,max_step)
    return [(a+b)/2 for a,b in zip(sequence,sequence[1:])]

def kerb(b, path, variant):
    panels = 2 if variant=='Link' else 2*max(1,round(path.length/1.15))
    slices = max(1,math.ceil(path.length/panels/.20))
    total = panels*slices
    profile = [(0,0),(.87,0),(.92,.026),(.92,.064),(.875,.090),
               (.74,.092),(.63,.102),(.30,.080),(.07,.034),(0,.009)]
    palette = [red if (i//slices)%2==0 else white for i in range(total)]
    b.extrusion([path.length*i/total for i in range(total+1)],profile,palette)

def guardrail(b,path,variant):
    for z in (.43,.78,1.13):
        # Two formed lobes per galvanized beam, with a recessed central web.
        profile = [(0,z-.145),(-.038,z-.120),(-.090,z-.080),
                   (-.083,z-.041),(-.019,z),(-.083,z+.041),(-.090,z+.080),
                   (-.038,z+.120),(0,z+.145),(.027,z+.145),(.027,z-.145)]
        b.extrusion(stations(path),profile,steel)
    for s in intervals(path,1.85):
        b.block(s,.26,.048,.30,.37,.096,concrete)
        b.block(s,.24,.655,.125,.14,1.17,zinc)
        for z in (.43,.78,1.13):
            b.block(s,.12,z,.15,.22,.12,zinc)
            b.block(s,-.035,z,.058,.044,.056,steel)
    if variant=='Link':
        for z in (.43,.78,1.13):
            b.block(path.length/2,.055,z,.19,.10,.22,zinc)

def fence(b,path,variant):
    for height in (.19,2.17):
        b.extrusion(stations(path),[(.035,height-.033),(.095,height-.033),
                                    (.095,height+.033),(.035,height+.033)],wire)
    for s in intervals(path,1.65):
        b.block(s,.16,.075,.30,.33,.15,concrete)
        b.block(s,.15,1.17,.09,.11,2.14,wire)
        b.block(s,.15,2.255,.11,.13,.045,zinc)
        b.block(s,.082,1.90,.125,.10,.065,zinc)
    # Thin rectangular wire sections retain the open grid in Unity without alpha maps.
    for s in intervals(path,.205):
        b.block(s,.057,1.175,.012,.012,1.97,wire)
    for i in range(1,10):
        z=.19+i*.197
        b.extrusion(stations(path,.65),[(.066,z-.006),(.078,z-.006),
                                      (.078,z+.006),(.066,z+.006)],wire)
    if variant=='Link':
        b.block(path.length/2,.107,1.175,.055,.05,1.94,zinc)

def tires(b,path,variant):
    count=max(1,round(path.length/.55))
    pitch=path.length/count
    for i in range(count):
        s=(i+.5)*pitch
        center=path.point(s,.31)
        radius=min(.269,pitch*.48*(1-(.31/path.radius if path.angle>0 else 0)))
        b.block(s,.31,.045,pitch*.95,.585,.09,concrete)
        for layer in range(4):
            z=.09+layer*.228
            profile=[(.53,.028),(.58,0),(.88,0),(1,.041),(1,.187),(.88,.228),(.58,.228),(.53,.199)]
            sides=12
            points=[center+Vector((radius*r*math.cos(j*math.tau/sides+layer*.12),
                                  radius*r*math.sin(j*math.tau/sides+layer*.12),z+h))
                    for r,h in profile for j in range(sides)]
            start=len(b.vertices)
            b.vertices.extend(points)
            for k in range(len(profile)):
                a=k*sides
                d=((k+1)%len(profile))*sides
                polygons=[(a+j,a+(j+1)%sides,d+(j+1)%sides,d+j) for j in range(sides)]
                material=rubber if k in (2,3,4) else sidewall
                if material not in b.materials:
                    b.materials.append(material)
                b.faces.extend(tuple(start+j for j in face) for face in polygons)
                b.indices.extend([b.materials.index(material)]*sides)
                b.smooth.extend([True]*sides)
        if variant=='Link':
            b.block(s,.31,.519,.058,.54,.86,wire)

def boundary(b,path,variant):
    profile=[(0,0),(.31,0),(.32,.071),(.30,.12),(.06,.12),(0,.073)]
    b.extrusion(stations(path),profile,concrete)
    for s in intervals(path,1.65):
        b.block(s,.167,.16,.248,.22,.08,zinc)
        b.block(s,.167,.39,.115,.12,.45,white)
        b.block(s,.102,.52,.079,.025,.087,reflector)
        b.block(s,.167,.615,.123,.128,.038,wire)
    if variant=='Link':
        b.block(path.length/2,.18,.127,.22,.19,.022,steel)

families = [
    ('Kerbs','Kerb',kerb),
    ('Guardrails','Guardrail',guardrail),
    ('Fences','Fence',fence),
    ('TireWalls','TireWall',tires),
    ('Boundaries','Boundary',boundary),
]
variants = [
    ('Straight',PathSection(4)),
    ('ArcL_R08_A22p5',PathSection(0,8,22.5)),
    ('ArcR_R08_A22p5',PathSection(0,8,-22.5)),
    ('ArcL_R16_A22p5',PathSection(0,16,22.5)),
    ('ArcR_R16_A22p5',PathSection(0,16,-22.5)),
    ('CornerL_R03_A45',PathSection(0,3,45)),
    ('CornerR_R03_A45',PathSection(0,3,-45)),
    ('Link',PathSection(1.2)),
]
layout = bpy.data.collections.new('Roadside module library')
scene.collection.children.link(layout)
modules = {}
for row,(category,stem,design) in enumerate(families):
    group = bpy.data.collections.new(category)
    layout.children.link(group)
    for column,(variant,path) in enumerate(variants):
        name = f'SM_Roadside_{stem}_{variant}'
        builder = Builder(path)
        design(builder,path,variant)
        obj = builder.finish(name,group,asset=True)
        # Reject malformed geometry before writing an asset.
        assert not obj.data.validate(verbose=True),name
        assert min(v.co.z for v in obj.data.vertices) >= -1e-5,name
        endpoint = path.point(path.length)
        obj['End X m'],obj['End Y m'] = endpoint.x,endpoint.y
        obj['End heading deg'] = math.degrees(path.angle)
        obj['Length m'] = path.length
        obj['Installation plane Z m'] = 0.0
        target = OUTPUT/category/(name+'.fbx')
        target.parent.mkdir(parents=True,exist_ok=True)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.export_scene.fbx(filepath=str(target),use_selection=True,object_types={'MESH'},
            apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
            use_triangles=True,add_leaf_bones=False,bake_anim=False,use_custom_props=True)
        obj.select_set(False)
        obj.location=(column*7.4,row*5.2,0)
        modules[(stem,variant)] = obj

# Store the module library by itself. Staging objects exist only during preview rendering.
from mathutils import Euler
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.shading.color_type='MATERIAL'
            view.region_3d.view_location=(28,10,0)
            view.region_3d.view_rotation=Euler((.54,0,0)).to_quaternion()
            view.region_3d.view_distance=65
            view.region_3d.view_perspective='ORTHO'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Roadside_Modules.blend'),compress=True)

for obj in modules.values():
    obj.hide_render=True
preview = bpy.data.collections.new('Preview assembly')
scene.collection.children.link(preview)

def show(stem,variant,x,y,z=0,angle=0):
    obj=modules[(stem,variant)].copy()
    preview.objects.link(obj)
    obj.location=(x,y,z)
    obj.rotation_euler.z=angle
    obj.hide_render=False

for i,(_,stem,_) in enumerate(families):
    ypos=(4-i)*3.1
    show(stem,'Straight',-8.2,ypos)
    show(stem,'ArcL_R08_A22p5',-3.2,ypos)
    show(stem,'CornerL_R03_A45',1.3,ypos)
    show(stem,'Link',5.0,ypos)
    show(stem,'ArcR_R08_A22p5',7.4,ypos+.65)

floor_mat=material('Preview backdrop',(.19,.23,.28),.86)
floor=Builder(PathSection(1))
floor.block(0,6,-.085,200,200,.17,floor_mat)
floor.finish('Preview backdrop',preview)
world=bpy.data.worlds.new('Studio daylight')
world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.47,.57,.73,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.37
scene.world=world
bpy.ops.object.light_add(type='SUN')
sun=bpy.context.object
sun.rotation_euler=(.48,-.65,-.42)
sun.data.energy=3.4
sun.data.angle=.12
bpy.ops.object.camera_add()
camera=bpy.context.object
scene.camera=camera
target=Vector((.8,6.4,.38))
camera.location=target+Vector((.3,-19,27))
camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.type='ORTHO'
camera.data.ortho_scale=22.2
scene.render.engine='CYCLES'
scene.cycles.samples=24
scene.cycles.use_denoising=True
scene.render.resolution_x=1700
scene.render.resolution_y=1120
scene.render.resolution_percentage=100
scene.render.filepath=str(HERE/'Roadside_Preview.png')
bpy.ops.render.render(write_still=True)
