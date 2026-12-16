"""Create the Alder low-poly woodland prop library and export model prefabs."""
import math
import random
from pathlib import Path

import bpy
from mathutils import Euler, Vector

here=Path(__file__).resolve().parent
output=here.parents[1]/'Assets'/'Model'/'Vegetation'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'

def material(name,color,rough=.82):
    mat=bpy.data.materials.new('M_Forest_'+name)
    mat.diffuse_color=(*color,1)
    mat.use_nodes=True
    shader=mat.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value=(*color,1)
    shader.inputs['Roughness'].default_value=rough
    return mat

bark=material('Bark',(.225,.101,.040))
bark_dark=material('BarkCrease',(.139,.058,.025))
pine=[material(name,color) for name,color in [
    ('PineDeep',(.037,.128,.063)),('PineGreen',(.064,.218,.091)),
    ('PineTips',(.118,.310,.117)),('PineOlive',(.143,.266,.073))]]
foliage=[material(name,color) for name,color in [
    ('LeafShade',(.079,.207,.038)),('LeafGreen',(.161,.355,.046)),
    ('LeafSun',(.265,.464,.068)),('LeafOlive',(.225,.315,.049))]]
grass=[material(name,color) for name,color in [
    ('GrassShade',(.119,.267,.030)),('GrassGreen',(.225,.416,.048)),
    ('GrassSun',(.339,.517,.070))]]
petals=[material(name,color) for name,color in [
    ('Buttercup',(.97,.55,.020)),('BlueFlax',(.097,.265,.81)),
    ('PinkCampion',(.80,.088,.269)),('Pollen',(.97,.67,.13))]]
stone=[material(name,color) for name,color in [
    ('RockShade',(.225,.235,.253)),('RockGrey',(.359,.365,.352)),
    ('RockWarm',(.49,.453,.381)),('Moss',(.176,.29,.063))]]

class Batch:
    def __init__(self):
        self.vertices,self.faces,self.materials,self.indices=[],[],[],[]

    def add(self,vertices,faces,materials):
        start=len(self.vertices)
        self.vertices.extend(vertices)
        mats=materials if isinstance(materials,list) else [materials]*len(faces)
        for face,mat in zip(faces,mats):
            if mat not in self.materials:
                self.materials.append(mat)
            self.indices.append(self.materials.index(mat))
            self.faces.append(tuple(start+i for i in face))

    def finish(self,name,collection):
        data=bpy.data.meshes.new(name)
        data.from_pydata(self.vertices,[],self.faces)
        data.update()
        assert not data.validate(),name
        obj=bpy.data.objects.new(name,data)
        collection.objects.link(obj)
        for mat in self.materials:
            data.materials.append(mat)
        for polygon,index in zip(data.polygons,self.indices):
            polygon.material_index=index
        return obj

def tube(batch,centers,radii,sides,rng,primary,secondary=None):
    verts=[]
    centers=[Vector(p) for p in centers]
    for i,(p,r) in enumerate(zip(centers,radii)):
        axis=(centers[min(i+1,len(centers)-1)]-centers[max(i-1,0)]).normalized()
        u=axis.cross(Vector((0,1,0))).normalized()
        v=axis.cross(u)
        for j in range(sides):
            theta=math.tau*j/sides
            verts.append(p+r*(u*math.cos(theta)+v*math.sin(theta))*rng.uniform(.9,1.1))
    # Keep the root seating surface exactly on the ground.
    if centers[0].z==0:
        for i in range(sides):
            verts[i].z=0
    faces=[tuple(reversed(range(sides)))]
    mats=[primary]
    for i in range(len(centers)-1):
        for j in range(sides):
            a=i*sides+j
            b=i*sides+(j+1)%sides
            faces.append((a,b,b+sides,a+sides))
            mats.append(secondary if secondary is not None and j in (1,4) else primary)
    faces.append(tuple(range(len(verts)-sides,len(verts))))
    mats.append(primary)
    batch.add(verts,faces,mats)

# A reusable icosphere topology; each lobe gets its own skew and radial perturbation.
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2)
proto=bpy.context.object
ico_verts=[v.co.copy() for v in proto.data.vertices]
ico_faces=[tuple(p.vertices) for p in proto.data.polygons]
bpy.data.objects.remove(proto,do_unlink=True)
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1)
proto=bpy.context.object
coarse_verts=[v.co.copy() for v in proto.data.vertices]
coarse_faces=[tuple(p.vertices) for p in proto.data.polygons]
bpy.data.objects.remove(proto,do_unlink=True)

def lobe(batch,center,scale,seed,palette,coarse=False,rock=False):
    rng=random.Random(seed)
    rotation=Euler((rng.uniform(-.25,.25),rng.uniform(-.25,.25),rng.uniform(0,math.tau))).to_matrix()
    proto,faces=(coarse_verts,coarse_faces) if coarse else (ico_verts,ico_faces)
    points=[]
    for p in proto:
        x,y,z=rotation@p
        factor=rng.uniform(.83,1.18)
        px=center[0]+scale[0]*(x+.14*z)*factor
        py=center[1]+scale[1]*(y-.10*x)*factor
        pz=max(0,center[2]+scale[2]*z*factor)
        points.append((px,py,pz))
    mats=[]
    for face in faces:
        z=sum(proto[i].z for i in face)/3
        if rock:
            mat=palette[3] if z>.50 and rng.random()<.59 else palette[2] if z>.26 else palette[0] if z<-.33 else palette[1]
        else:
            mat=palette[2] if z>.42 else palette[0] if z<-.30 else palette[1]
        mats.append(mat)
    batch.add(points,faces,mats)

def conifer(seed,height,radius,tiers,lean,variant):
    rng=random.Random(seed)
    trunk,canopy=Batch(),Batch()
    tube(trunk,[(0,0,0),(.015,-.012,height*.13),(lean*.39,.06,height*.49),
                (lean,.12,height*.90)],
         [radius*.151,radius*.109,radius*.068,radius*.024],7,rng,bark,bark_dark)
    sides=12
    low=.21 if tiers>=6 else .18
    for level in range(tiers):
        t=level/(tiers-1)
        z0=height*(low+(.70-low)*t)
        apex=height*(1 if level==tiers-1 else low+(.70-low)*t+.26)
        width=radius*(1-.74*t)*rng.uniform(.91,1.09)
        x0=lean*(.38+.60*t)+rng.uniform(-.09,.09)*width
        y0=rng.uniform(-.16,.16)*width
        phase=rng.uniform(0,math.tau)
        verts=[(x0,y0,z0+.045*height)]
        for i in range(sides):
            a=phase+math.tau*i/sides
            flare=(1 if i%2==0 else .76)*rng.uniform(.87,1.16)
            dx,dy=math.cos(a),math.sin(a)
            verts.append((x0+width*flare*dx,y0+width*flare*dy,
                          z0+height*(.018 if i%2 else -.018)+rng.uniform(-.01,.01)*height))
        for i in range(sides):
            a=phase+math.tau*i/sides
            verts.append((x0+width*.56*math.cos(a),y0+width*.56*math.sin(a),
                          z0+(apex-z0)*.42+rng.uniform(-.011,.011)*height))
        top=len(verts)
        verts.append((x0+lean*.26,y0+width*.10,apex))
        faces=[]; mats=[]
        for i in range(sides):
            a=1+i
            b=1+(i+1)%sides
            faces.extend(((0,b,a),(a,b,b+sides),(a,b+sides,a+sides),(a+sides,b+sides,top)))
            mats.extend((pine[0],pine[1],pine[3 if variant==2 else 1],
                         pine[2 if level>=tiers-2 or i%4==0 else 1]))
        canopy.add(verts,faces,mats)
    return trunk,canopy

def broadleaf(seed,height,spread,style):
    rng=random.Random(seed)
    trunk,crown=Batch(),Batch()
    lean=(-.18,.13,.33)[style]
    base=spread*.14
    tube(trunk,[(0,0,0),(-.08,0,height*.12),(lean*.48,.025,height*.35),
                (lean,.10,height*.70)],[base,base*.76,base*.42,base*.22],7,rng,bark,bark_dark)
    count=(5,6,4)[style]
    for i in range(count):
        angle=i*math.tau/count+style*.55
        outward=spread*rng.uniform(.49,.74)
        cx=math.cos(angle)*outward+lean
        cy=math.sin(angle)*outward
        cz=height*(.56+rng.uniform(-.10,.14))
        tube(trunk,[(lean*.56,.03,height*rng.uniform(.28,.43)),(cx*.66,cy*.66,cz*.84),
                    (cx,cy,cz)],[base*.42,base*.23,base*.10],5,rng,bark,bark_dark)
        r=spread*rng.uniform(.47,.62)
        lobe(crown,(cx,cy,cz),(r,r*rng.uniform(.83,1.12),height*.20),
             seed+20+i,foliage,coarse=(i%3!=0))
    lobe(crown,(lean,.13,height*.77),(spread*.69,spread*.61,height*.23),seed+63,foliage)
    if style==1:
        lobe(crown,(lean-.58,.41,height*.86),(spread*.36,spread*.39,height*.14),seed+72,foliage,True)
    return trunk,crown

def shrub(seed,height,width,variant):
    result=Batch()
    rng=random.Random(seed)
    for i in range(5+variant):
        theta=(i+.38)*2.39
        reach=width*(.38 if i else .12)
        x=reach*math.cos(theta)*rng.uniform(.6,1.05)
        y=reach*math.sin(theta)*rng.uniform(.48,.85)
        r=width*rng.uniform(.23,.38)
        z=height*rng.uniform(.40,.68)
        lobe(result,(x,y,z),(r,r*.83,height*.45),seed+i,foliage,coarse=(i%2==0))
    return result

def blade(batch,x,y,height,width,theta,bend,mat):
    a=Vector((math.cos(theta),math.sin(theta),0))
    b=Vector((-a.y,a.x,0))
    p=Vector((x,y,0))
    middle=p+a*bend*.43+Vector((0,0,height*.60))
    top=p+a*bend+Vector((0,0,height))
    # The folded blade is a tiny solid, visible from both sides without alpha.
    vertices=[p-b*width/2,p+b*width/2,p-a*width*.25,
              middle-b*width*.32,middle+b*width*.32,middle-a*width*.29,top]
    faces=[(2,1,0),(0,1,4,3),(1,2,5,4),(2,0,3,5),(3,4,6),(4,5,6),(5,3,6)]
    batch.add(vertices,faces,mat)

def tuft(seed,height,width,variant):
    batch=Batch()
    rng=random.Random(seed)
    for i in range(8+variant*3):
        theta=i*2.399+rng.uniform(-.23,.23)
        reach=rng.uniform(.04,.34)*width
        blade(batch,math.cos(theta)*reach,math.sin(theta)*reach,
              height*rng.uniform(.51,1),width*rng.uniform(.09,.15),theta,
              width*rng.uniform(.27,.83),grass[i%3])
    return batch

def flowers(seed,height,variant):
    batch=Batch()
    rng=random.Random(seed)
    for i in range(3+variant):
        theta=i*2.399
        x,y=.105*math.cos(theta),.105*math.sin(theta)
        z=height*rng.uniform(.64,1)
        dx,dy=x*.41,y*.41
        tube(batch,[(x,y,0),(x+dx*.2,y+dy*.2,z*.57),(x+dx,y+dy,z)],
             [.014,.01,.007],4,rng,grass[0])
        for t in range(2):
            blade(batch,x,y,z*(.35+.10*t),.038,theta+t*2,.11,grass[1])
        petals_count=6 if variant==1 else 5
        top=(x+dx,y+dy,z)
        for j in range(petals_count):
            angle=j*math.tau/petals_count
            a=Vector((math.cos(angle),math.sin(angle),0))
            b=Vector((-a.y,a.x,0))
            p=Vector(top)
            r=.069 if variant==0 else .052
            verts=[p+a*.014,p+a*r*.67-b*r*.27,
                   p+a*r+Vector((0,0,.014)),p+a*r*.67+b*r*.27,
                   p+a*r*.55+Vector((0,0,.022))]
            batch.add(verts,[(0,1,4),(1,2,4),(2,3,4),(3,0,4),
                            (0,3,2,1)],petals[variant])
        lobe(batch,(top[0],top[1],z+.014),(.026,.026,.017),seed+i,[petals[3]]*3,True)
    return batch

def rock(seed,width,height,variant):
    batch=Batch()
    lobe(batch,(0,0,height*.39),(width*.53,width*(.31 if variant==0 else .42),height*.63),
         seed,stone,coarse=(variant==0),rock=True)
    if variant==2:
        lobe(batch,(width*.39,-width*.15,height*.19),(width*.22,width*.19,height*.32),
             seed+11,stone,coarse=True,rock=True)
    return batch

def group(name,parent):
    collection=bpy.data.collections.new(name)
    parent.children.link(collection)
    return collection

library=group('Alder woodland assets',scene.collection)
families=[
    ('Trees','TallConifer',(10.1,12.2,11.0),'tree'),
    ('Trees','MidConifer',(5.9,7.4,6.5),'tree'),
    ('Trees','Broadleaf',(7.3,8.5,7.9),'tree'),
    ('Trees','SmallTree',(2.9,3.8,4.4),'tree'),
    ('Shrubs','Shrub',(.74,1.10,1.42),'ground'),
    ('Grass','GrassTuft',(.24,.42,.58),'ground'),
    ('Flowers','Wildflower',(.28,.37,.44),'ground'),
    ('Rocks','FieldRock',(.38,.79,1.25),'ground'),
]

def export(name,target,root,pieces):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in [root,*pieces]:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=str(target),use_selection=True,object_types={'EMPTY','MESH'},
        axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
        use_triangles=True,add_leaf_bones=False,bake_anim=False)
    bpy.ops.object.select_all(action='DESELECT')

folders={key:group(key,library) for key in ('Trees','Shrubs','Grass','Flowers','Rocks')}
assets=[]
for family,(folder,stem,heights,kind) in enumerate(families):
    for variant,height in enumerate(heights):
        seed=208+family*101+variant*17
        name=f'SM_Forest_{stem}_{chr(65+variant)}'
        collection=group(name,folders[folder])
        collection.asset_mark()
        if family in (0,1):
            radius=height*((.230,.177,.212) if family==0 else (.253,.212,.263))[variant]
            trunk,crown=conifer(seed,height,radius,6 if family==0 else 5,(-.38,.24,.67)[variant],variant)
            batches=[('Trunk',trunk),('Crown',crown)]
        elif family in (2,3):
            trunk,crown=broadleaf(seed,height,height*(.30,.26,.23)[variant],variant)
            batches=[('Trunk',trunk),('Crown',crown)]
        elif family==4:
            batches=[('Foliage',shrub(seed,height,(1.44,1.98,2.12)[variant],variant))]
        elif family==5:
            batches=[('Blades',tuft(seed,height,(.33,.48,.64)[variant],variant))]
        elif family==6:
            batches=[('Blooms',flowers(seed,height,variant))]
        else:
            batches=[('Stone',rock(seed,(.82,1.56,2.41)[variant],height,variant))]
        if kind=='ground':
            batch=batches[0][1]
            bottom=min(v[2] for v in batch.vertices)
            batch.vertices=[(v[0],v[1],v[2]-bottom) for v in batch.vertices]
        parent=bpy.data.objects.new(name,None)
        collection.objects.link(parent)
        parent.empty_display_size=.12 if kind=='ground' else .30
        meshes=[]
        triangle_count=0
        for part,batch in batches:
            obj=batch.finish(name+'_'+part,collection)
            obj.parent=parent
            obj.data.calc_loop_triangles()
            triangle_count+=len(obj.data.loop_triangles)
            meshes.append(obj)
        assert triangle_count<=720,(name,triangle_count)
        assert min(v.co.z for obj in meshes for v in obj.data.vertices)>=-1e-6,name
        parent['Triangles']=triangle_count
        target=output/folder/(name+'.fbx')
        target.parent.mkdir(parents=True,exist_ok=True)
        export(name,target,parent,meshes)
        assets.append((family,variant,name,parent,meshes))
        print(name,triangle_count,flush=True)

# Arrange the real-size masters for browsing. No preview floor is saved with the assets.
for family,variant,_,parent,_ in assets:
    family_spacing=7 if family<4 else 2.8
    parent.location=((variant-1)*family_spacing, (3-family)*8 if family<4 else -(family-3)*3.5,0)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.shading.color_type='MATERIAL'
            view.overlay.show_overlays=False
            view.region_3d.view_location=(0,5,3)
            view.region_3d.view_distance=46
            view.region_3d.view_rotation=Euler((.77,0,.13)).to_quaternion()
            view.region_3d.view_perspective='ORTHO'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(here/'Alder_Vegetation.blend'),compress=True)

stage=group('Render staging',scene.collection)
floor_material=material('PreviewSlate',(.144,.168,.184),.9)
batch=Batch()
batch.add([(-200,-200,-.004),(200,-200,-.004),(200,200,-.004),(-200,200,-.004)],[(0,1,2,3)],floor_material)
batch.finish('Preview floor',stage)
world=bpy.data.worlds.new('Cool fill')
world.use_nodes=True
background=world.node_tree.nodes.get('Background')
background.inputs[0].default_value=(.47,.59,.76,1)
background.inputs[1].default_value=.52
scene.world=world
sun_data=bpy.data.lights.new('Warm sunlight','SUN')
sun_data.energy=3.1
sun_data.angle=.13
sun_data.color=(1,.93,.81)
sun=bpy.data.objects.new('Warm sunlight',sun_data)
stage.objects.link(sun)
sun.rotation_euler=(.48,-.72,-.40)
cam_data=bpy.data.cameras.new('Gallery')
cam_data.type='ORTHO'
cam=bpy.data.objects.new('Gallery',cam_data)
stage.objects.link(cam)
scene.camera=cam
scene.render.engine='CYCLES'
scene.cycles.samples=24
scene.cycles.use_denoising=True
scene.render.resolution_x=1900
scene.render.resolution_y=1150

def preview(tree_view):
    for family,variant,name,parent,meshes in assets:
        visible=(family<4)==tree_view
        for obj in meshes:
            obj.hide_render=not visible
        if not visible:
            continue
        if tree_view:
            parent.location=((variant-1)*5.7+(family%2)*18-9,
                             11 if family<2 else -6,0)
        else:
            parent.location=((variant-1)*2.23+(family%2)*6.0-3,
                             3.1 if family<6 else -1.0,0)
        parent.rotation_euler.z=.22*(variant-1)
    target=Vector((0,2.5,5.1) if tree_view else (0,.92,.4))
    cam.location=target+Vector((.45,-40,26) if tree_view else (.1,-13,8.4))
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=39.4 if tree_view else 14.4
    scene.render.filepath=str(here/('Vegetation_Trees.png' if tree_view else 'Vegetation_Understory.png'))
    bpy.ops.render.render(write_still=True)
preview(True)
preview(False)
