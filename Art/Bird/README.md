# 栖羽双鸟模型与实拍对照

本目录包含两种成年原色鹦鹉的造型源文件、生成程序、静态检视图与运行时资产检查程序。模型、纹理、羽片、眼睑与展翼形变均从参数生成。参考照片只用于比对轮廓与羽色，不随程序分发。

| 物种 | 可编辑工程 | Godot 资源 | 静姿喙尖至尾尖直线 | 三角面 |
| --- | --- | --- | --- | --- |
| 雄性玄凤鹦鹉 *Nymphicus hollandicus* | `Qiyu-Cockatiel.blend` | `../../Desktop/Assets/Bird.glb` | 33.06 cm | 98,788 |
| 桃脸牡丹鹦鹉 *Agapornis roseicollis* | `Qiyu-Lovebird.blend` | `../../Desktop/Assets/Lovebird.glb` | 15.80 cm | 89,316 |

长度由模型挂点直接计算，不代表对某一只实鸟的测量结果。图像中没有脚，腿、趾、爪与落脚接触由运行时运动系统生成。原生文件已打包纹理并配置摄影棚，打开后按 F12 即可渲染三分之四视角。灯光与相机在导出 GLB 后创建。连续颈部转向需要 Godot 的姿态着色器。

| 玄凤 | 桃脸 |
| --- | --- |
| ![玄凤静姿](three.png) | ![桃脸静姿](love-three.png) |
| ![玄凤头颈](head.png) | ![桃脸头颈](love-head.png) |
| ![玄凤展翅与尾羽](flying.png) | ![桃脸展翅与尾羽](love-flying.png) |

## 参考依据与造型修订

- [维多利亚博物馆的玄凤档案与野外照片](https://collections.museumsvictoria.com.au/species/12555)中，喙根深埋于额羽，喉部下缘偏淡，后颈沿肩线倾斜过渡。初版三段独立曲面在低头和侧转时会露出一圈暗接缝。现将头、颈、胸、背与腹部连成一个曲面，改用连续色场。同步调整深灰喙、额羽覆盖范围、眼与耳羽斑的占比、冠羽尖颜色和胸部灰调。
- [玄凤侧倾观察](https://commons.wikimedia.org/wiki/File:Cockatiel_3.jpg)、[正面停栖](https://commons.wikimedia.org/wiki/File:Nymphicus_hollandicus_Karratha_1.jpg)与[低头及飞行](https://commons.wikimedia.org/wiki/File:Nymphicus_hollandicus_Karratha_6.jpg)可帮助判断冠羽、肩颈、翼斑和长尾的相对比例。参考[世界鹦鹉信托基金的种属档案](https://parrots.org/encyclopedia/cockatiel/)区分成年雄鸟与雌鸟、幼鸟。当前模型按成年雄鸟处理，不给尾羽添加雌鸟常见的横斑。
- [桃脸自然侧姿](https://commons.wikimedia.org/wiki/File:Agapornis_roseicollis_339534050.jpg)与 [Giles Laurent 拍摄的桃脸相依照](https://commons.wikimedia.org/wiki/File:087_Rosy-faced_lovebird_couple_cuddling_in_Damaraland_Photo_by_Giles_Laurent.jpg)显示短尾、丰厚脸颊、窄眼缘、橘红额和浅角色喙。桃脸有独立躯干截面、喙与眼睛参数，头顶平顺，无冠羽。
- [桃脸飞行实拍](https://commons.wikimedia.org/wiki/File:162_Rosy-faced_lovebird_in_flight_in_Damaraland_Photo_by_Giles_Laurent.jpg)与[世界鹦鹉信托基金的桃脸档案](https://parrots.org/encyclopedia/rosy-faced-lovebird/)用于比较蓝腰、绿色尾羽、两侧红黑斑及飞羽分区。[奥杜邦鸟类指南](https://www.audubon.org/field-guide/bird/rosy-faced-lovebird)给出的成鸟长度和翼展范围用于设置整体尺度。

这些比对主要依据二维轮廓和色块，未用同一实鸟的多视角标定数据。逆光、曝光与羽毛蓬松程度会影响观感。极端转头时，颈侧纹理可能被拉长。半展翅时羽缘可能互穿。羽片以带弯度的双面曲面近似，极窄侧视角会使尾羽显薄。上下翼共用羽片颜色，桃脸翼腹的灰蓝层次仍可细化。

## 结构与可复现性

坐标按 Godot 约定，Y 向上，Z 向前，1 单位为 1 分米。原点放在双足之间的栖杠顶端。Blender 以 Z 向上存储，转换见 `cockatiel.py` 中的 `xyz`。该文件同时提供两个物种公用的材质、网格、UV 和噪声函数。

- `grey_body.py` 和 `rose_body.py` 分别控制前后轮廓、半宽、姿态枢轴及色区。`down.py` 连续插值这些斜截面，并加入方向随部位变化的细羽。
- `grey_bill.py`、`rose_bill.py` 定义两种喙的截面与颜色。`features.py` 生成角膜、虹膜、细小反光和带闭眼形变的上下眼睑。
- `plumes.py` 定义双侧羽片、羽轴走向与弧度。`grey_flight.py`、`rose_flight.py` 控制物种独有的尾形、肩部截面和色调。`wings.py` 生成初级飞羽、次级飞羽、覆羽和肩羽，为同一拓扑提供收拢与展开两种形态。

```text
Body
├── LegP
├── Plumage
├── Neck
│   └── Head
│       ├── Bill / BeakTip
│       ├── Jaw
│       ├── Gaze
│       ├── Lids [Blink]
│       └── Crest  仅玄凤
├── WingP [Spread]
├── WingN [Spread]
└── Tail [Fan] / TailTip
```

`Plumage` 的第一层 UV 承载连续颜色。第二层 UV 的 X 分量为头部变形权重，Y 分量在 glTF 中为 `1-t`。以静姿世界坐标 `y, z` 计算，玄凤使用 `t = clamp((y + 0.258*(z - 0.36) - 0.815) / 0.410, 0, 1)`，桃脸使用 `t = clamp((y + 0.258*(z - 0.225) - 0.496) / 0.270, 0, 1)`。两者权重均为 `t²(3-2t)`。不要让导入器自动覆盖第二层 UV。

## 重建与检查

在当前目录打开 PowerShell，使用 Blender 5.3 自带 Python 与 NumPy。下方命令会覆盖两份模型的原生文件和 GLB。把 `WRITE_GLB` 设为 `blend` 可单独重建原生文件。若只需检视，先把 `WRITE_GLB` 设为 `0`，保留渲染参数。

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
$env:WRITE_GLB = '1'
$env:BIRD_RENDER = 'side,back,three,head,flying,front'
$env:BIRD_RES = '830'
$env:BIRD_SAMPLES = '13'
foreach ($species in @('cockatiel','lovebird')) {
    $env:BIRD_SPECIES = $species
    & $blender --background --factory-startup --python-exit-code 1 --python make.py
    if ($LASTEXITCODE -ne 0) { throw "Failed to generate $species" }
}
& $blender --background --factory-startup --python-exit-code 1 --python verify.py
```

`verify.py` 可独立运行，只读检查两份 GLB 的网格索引、有限数值、UV 权重、材质、关键挂点、父子层级、静姿与形变范围。该检查覆盖模型数据。实际动作需要在运行版本中观察停栖、转头、理羽、觅食、眨眼与展翅。

`BIRD_RENDER` 留空可跳过渲染。额外检视角度包括 `middle`、`blink`、`wing` 和 `above`。输出图像均由 Blender Cycles 程序渲染，与实机光照有差异。

