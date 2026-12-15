# 栖羽 v0.18 · 组件与素材来源

Windows x64 版随附 Godot 引擎和 .NET 运行时。下列许可文本与作者名单均保留上游原文。复制或打包程序时，请将本页和 `Notices` 文件夹放在一起。

## 随程序分发的组件

| 组件 | 版本与用途 | 本地原文 |
| --- | --- | --- |
| Godot Engine 与 GodotSharp | Godot 4.8 stable .NET 版，GodotSharp 4.8.0。用于运行三维场景、界面、音频和 C# 脚本 | [MIT 许可](Notices/Godot-LICENSE.txt) · [作者名单](Notices/AUTHORS.md) · [引擎第三方声明](Notices/Godot-COPYRIGHT.txt) |
| Microsoft.NETCore.App.Runtime.win-x64 | 10.0.16。随包提供 C# 运行环境 | [MIT 许可](Notices/DotNet-LICENSE.txt) · [运行时第三方声明](Notices/DotNet-THIRD-PARTY-NOTICES.txt) |

Godot 文件取自[与本版 GodotSharp 对应的引擎源码](https://github.com/godotengine/godot/tree/6b1d9928daae3867beddb1110a99468b4b09cf34)。完整的第三方清单覆盖引擎源码库，范围可能大于本次 Windows 导出使用的部分。另见 [Godot 官方许可说明](https://godotengine.org/license/)。

.NET 文件取自 [Microsoft.NETCore.App.Runtime.win-x64 10.0.16 官方包](https://www.nuget.org/packages/Microsoft.NETCore.App.Runtime.win-x64/10.0.16) 内的 `LICENSE.TXT` 和 `THIRD-PARTY-NOTICES.TXT`。

## 系统组件与制作工具

存档调用 Windows 自带的 `winsqlite3.dll`。中文界面按系统可用性选用微软雅黑 UI、微软雅黑、黑体和 Segoe UI 等字体。数据库系统库和系统字体均由本机提供。

Blender 用于生成、检视和导出模型。Godot 编辑器与 .NET SDK 用于构建程序。体验包不含这些工具。

## 项目素材

- 原色玄凤与桃脸牡丹的网格、羽色纹理、羽片和形变由项目内的建模脚本生成。制作人员用实拍照片比对体形和羽色，参考照片留在制作环节。工程中的 `Art/Bird/README.md` 列出图源与制作方法。
- 鸟舍、栖木、滑盖玩具、足部动作、图标及界面由本项目的场景代码、着色器与矢量图形构成。口哨、鸟鸣、振翅和接触音由 `Core/Phonation.cs`、`Core/Acoustics.cs` 与 `Desktop/Soundscape.cs` 在本机合成。麦克风录音使用 Windows 系统接口。

## 可选的城市天气

天气由 [Open-Meteo](https://open-meteo.com/) 提供，参见[预报与当前数据接口](https://open-meteo.com/en/docs)、[地名检索](https://open-meteo.com/en/docs/geocoding-api)和[服务条款](https://open-meteo.com/en/terms)。地名与坐标基于 [GeoNames](https://www.geonames.org/)。数据按 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 署名使用。城市坐标保留两位小数，程序换算时区与气压单位，估算立面风速，使用西向垂直面的辐照度计算日照，并模拟室内条件。本机个人体验使用免费非商业接口，商业发行前需按供应商条款安排服务。

上游许可分别适用于对应组件。本仓库原创代码、模型、纹理、截图与文档由 Wenshuishi0528 依 [CC BY-NC 4.0](LICENSE) 授权。第三方许可及外部服务条款独立适用。
