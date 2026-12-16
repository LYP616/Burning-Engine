# Alder Circuit

## Blender

打开 `Alder_Circuit.blend`。场景以米为单位，主赛道中心线约 3.8 km，沥青宽 11.5 m，路肩位于沥青宽度之外。集合按跑道、地形、护栏、维修区、看台、森林和碰撞组织。相机包含路线总览、维修区、起跑直道和内场制动区视角。

平面路线和主要设施分区依据参考图描绘。参考图是透视渲染，高差、横坡、建筑尺寸和道路比例采用游戏场景设定。道路最大横坡约 4.69°，全圈做了 760 个截面检查。

需要修改线形时，在 `build_circuit.py` 中编辑 `TRACE`、`LAP` 或 `WIDTH`。`TRACE` 的坐标与原参考图的像素位置对应，场景内 `Alignment_Centerline_3800m` 可用来查看采样后的路线。修改后在项目根目录运行下面的命令，重建 Blender 文件和 Unity FBX。加上 `-- render` 可刷新三张预览。

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe' --background --factory-startup --python-exit-code 1 --python 'AlderCircuit/build_circuit.py'
```

## Unity

在当前项目中把 `Assets/Model/AlderCircuit/Alder_Circuit.fbx` 拖入目标场景，保留根节点缩放 `(1, 1, 1)`。`Spawn_Start` 是起跑位置参考。原有游戏场景和赛车代码可继续独立使用。

`Assets/Editor/AlderCircuitImport.cs` 对该 FBX 的 `COL_` 网格自动关闭渲染，配置静态 MeshCollider 并引用同目录下的物理材质。用菜单 **Tools → Alder Circuit → Validate Import** 检查碰撞体、物理材质和起跑点。轮胎采用自定义抓地力曲线的车辆，需要从轮下碰撞体读取相应路面并换算抓地力。该车控接入步骤适用于基于射线或 WheelCollider 的车辆系统。

| 路面 | 动摩擦系数 | 静摩擦系数 |
| --- | ---: | ---: |
| 沥青 | 0.98 | 1.04 |
| 路肩 | 0.75 | 0.82 |
| 草地 | 0.35 | 0.42 |
| 砂石 | 0.53 | 0.62 |
| 护栏及设施 | 0.38 | 0.42 |

FBX 往返导入检查通过，共有 33 个碰撞网格。森林按地块合并，便于视锥裁剪。Blender 使用程序化 PBR 节点，Unity 版本使用 FBX 材质、细节纹理与导入器配置的光滑度和金属度。

导入器已使用 Unity 2021.3 的程序集通过离线编译。本机 Unity 编辑器授权阻止了运行时验收，整圈试驾和车辆抓地力调校仍需在已授权的编辑器中进行。
