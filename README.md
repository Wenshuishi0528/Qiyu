# 栖羽 · Qiyu

**一座会自己过日子的 3D 鸟舍。**

两只桃脸牡丹停在同一根栖木上。一只慢慢低下头，另一只可能凑近，替它梳理自己够不到的羽毛，也可能侧过头，继续休息。它们过去怎样相处，会影响这一次的回应。

![两只桃脸牡丹在栖木上互相理羽](screenshots/peachmutual.png)

栖羽是一款以动物行为学和人工生命为设计基础的虚拟鹦鹉生态模拟系统。即使你不操作，鸟儿也会在运行中的鸟舍里觅食、探索、休息，逐渐形成各自的习惯。

**当前版本 v0.18**　·　Windows x64　·　默认离线　·　[查看完整更新记录](CHANGELOG.md)

[构建与运行](#构建与运行) · [操作说明](操作说明.md) · [模型工程](Art/Bird/README.md) · [测试与数据](Trials/自主生活试验.md) · [非商业许可](#许可)

本仓库公开 v0.18 源码、可编辑的 Blender 模型、运行所需的素材及模拟试验。Windows 成品包暂不提供下载。

## 让它学一段新旋律

在「布置 → 口哨」里点出几个音，或主动录制一段短口哨。鸟儿从声音里辨认音高和停顿，可能先练最后几个音，再根据自己唱出的声音调整动作。可以分别回听每只鸟的初次和最近一次试唱。参见[发声模型](Core/Phonation.cs)、[学习过程](Core/VocalLearning.cs)和[冻结学习对照](Trials/MelodyTests.cs)。

![双鸟教学界面与试唱回听](screenshots/practice.png)

## 同一间屋子，不同的感受

开窗、拉帘、制冷、供暖和加湿会改变室内环境。鸟儿会根据所在位置的气流、温湿度和日照调整姿势，并记住在不同时间去过的地方。可选城市天气或本地测量文件。模拟参数和试验结果描述虚拟鸟舍中的行为，尚未经过真实个体的长期校准。

| 窗户与窗帘 | 个体体感与栖位经验 |
| --- | --- |
| ![窗边近景](screenshots/curtains.png) | ![个体体感与栖位经验](screenshots/sensation.png) |

## 在鸟舍里能观察到什么

以下为早期版本的实验区和行为演示。

### 它会选一条怎样的路？

玄凤可以沿着相邻食台迈步，桃脸牡丹会用喙和脚配合爬梯。栖位的高度、距离和连接方式都会影响路线。试着架起一座木桥，看看它下一次去喝水时怎样走。

![日光房全景，玄凤站在食台上方的栖木上](screenshots/start.png)

### 它还记得那声口哨吗？

如果某种口哨响起后常常出现食盒，过一段时间，鸟儿听到这段声音就可能先望向食盒。改变随后发生的事情，它的预期也会跟着调整。每只鸟都保留自己的经历，从幼鸟成长到成年也会带着这些记忆。

| 玄凤互理羽 | 个体经历与声音预期 |
| --- | --- |
| ![一只玄凤低头接受同伴理羽](screenshots/mutual.png) | ![个体档案中的成长足迹和三种口哨](screenshots/biography.png) |

### 旧经验能帮它打开新食盒吗？

v0.18 把滑钮和门闩组合进同一件玩具。鸟儿可以先尝试任意一扣，再根据滑动、受阻和取食的结果调整选择。换一下开启顺序，就能观察它会坚持原来的做法多久。

| 布置鸟舍与双扣盒 | 桃脸牡丹尝试拨动门闩 |
| --- | --- |
| ![选择鸟舍和双扣食盒](screenshots/apparatus.png) | ![桃脸牡丹用喙拨动右侧扣件](screenshots/handle.png) |

## 一次学习对照

在 64 组模拟中，每只鸟都先分别练习滑钮和门闩，再从同一时刻复制出两份状态，第一次接触双扣盒。两组都能继续学习，区别在于能否把旧经验用于新组合。

| 条件 | 前四次尝试内打开双扣盒 |
| --- | ---: |
| 允许沿用旧经验 | 49 / 64 |
| 关闭经验迁移 | 34 / 64 |

这项测试衡量模拟系统在这组装置上的技能迁移，数据来自程序内部的对照实验。

## 构建与运行

目标平台为 Windows x64。已验证的组合为 Godot 4.8 stable .NET、.NET SDK 10.0.405 和 PowerShell 7。仓库含 GLB 和纹理，只有重新制作模型时需要 Blender 5.3。

1. 将 .NET SDK 解压至 `%LOCALAPPDATA%\QiyuTools\dotnet`，确保该目录下有 `dotnet.exe`。将 Godot .NET 解压至同一工具目录下的 `Godot_v4.8-stable_mono_win64`，保留 GodotSharp 和控制台程序。
2. 通过编辑器安装同版本 .NET 导出模板。首次还原依赖需要访问 NuGet，或预先准备离线缓存。
3. 在仓库根目录执行以下命令。第一条准备脚本使用的 SDK 路径。构建脚本还会自动导入资源、核对九份 CSV，并在隔离存档中启动两次。

```powershell
$kit = Join-Path $env:LOCALAPPDATA 'QiyuTools'
./Build.ps1 -ToolsPath $kit
```

运行脚本输出的 `Outputs/win64-*/Qiyu.exe`。调试时也可以用 Godot .NET 打开 [Desktop/project.godot](Desktop/project.godot)。脚本使用默认工具目录时与 [NuGet.Config](NuGet.Config) 一致，换目录时请同步调整 Engine 包源。

只测试行为模型时，使用 PATH 中的 .NET 10 SDK 即可。

```powershell
dotnet run --project Trials -c Release -- --field Outputs/field
```

[Core](Core) 负责决策、记忆、运动、声音和环境。[Desktop](Desktop) 负责三维画面、输入、声音播放和本机存档。[Trials](Trials) 包含模拟测试与逐档数据。正常使用的鸟舍位于 `%APPDATA%\Qiyu`，请勿将存档、录音和个人设备数据提交到仓库。

## 许可

© 2026 Wenshuishi0528。除单独标注的第三方内容外，栖羽的原创源代码、模型、纹理、截图和文档采用 [CC BY-NC 4.0 署名—非商业性使用](https://creativecommons.org/licenses/by-nc/4.0/deed.zh-hans)。允许非商业复制、修改和分享。分享时请注明作者与来源，附许可链接并标明改动。商业使用须另获授权。

建议署名为「[栖羽 · Qiyu](https://github.com/Wenshuishi0528/Qiyu)，Wenshuishi0528，CC BY-NC 4.0」。本项目限制商业使用，属于源码公开项目。详见[许可全文](LICENSE)和[第三方声明](NOTICE.md)。
