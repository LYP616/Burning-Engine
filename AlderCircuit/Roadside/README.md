# 赛道附属设施

Unity 模型在 `Assets/Model/Roadside`，按 Kerbs、Guardrails、Fences、TireWalls 和 Boundaries 分类。文件名采用 `SM_Roadside_<设施>_<模块>.fbx`。

| 模块后缀 | 尺寸 |
| --- | --- |
| Straight | 4 m |
| Link | 1.2 m |
| ArcL / ArcR · R08 / R16 · A22p5 | 左弯或右弯，半径 8 / 16 m，圆心角 22.5° |
| CornerL / CornerR · R03 · A45 | 左转角或右转角，半径 3 m，圆心角 45° |

Blender 模块以米为单位。模块局部原点位于起点，初始切线沿 +X，赛道路面在模块右侧（−Y），安装基准为 Z=0。物件属性中的 End X m、End Y m 和 End heading deg 是末端坐标与切线方向。将下一段的原点和初始切线对齐至该末端；上坡、下坡和有横坡的地段按当地道路横断面调整基座姿态。曲线半径以安装基准为准，路肩向路外延伸 0.92 m。

Blend 文件以阵列展示资产。FBX 中各模块均位于自身起始原点。路肩的每段从红色开始、以白色结束，可以连续交替铺设。
