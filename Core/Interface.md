# 栖羽 v0.13 · 核心接口

## 桌面入口

```csharp
var home = Flock.Adopt(Species.PeachFaced, LifeStage.Adult, 37UL);
home.Join(73UL, LifeStage.Juvenile, upbringing: true);
home.AutomaticLight();
home.SetBridge(true);
home.ConfigurePuzzle(true, boltFirst: false);
home.Advance(1.0 / 60);
var resumed = Flock.Load(home.Save());
```

- 生活空间编号为 3（笼内）和 4（房间）。编号 0、1、2 保留实验布局。新领养的鸟从 3 开始。发起切换时调用 `RequestLayout(n)`，如 `PendingLayout>=0` 则在世界步进后尝试 `Rehouse(PendingLayout)`，直到成功。请求当前编号可取消等待。
- `S.Digestion` 保留个体进食、饮水的转运与排泄状态，`S.Floor` 由当前活动的两只鸟共享。使用 `home.Clean()` 清扫当前环境。两种生活空间对应同一地面。
- `Memory.Comfort` 对应窗边、攀爬树和书桌的停留经验。自然离开时用停留时长和这次访问的最高警觉更新。夜间与主动召回不参与更新。
- 生产入口 `Flock.Adopt` 对新成鸟预演 12 个模拟小时的幼年，使用独立的机关与动作流。实验入口 `new Flock(species, stage, seed)` 可产生同年龄、无预演的干净起点。已有个体升级时延续原经历。
- 共享鸟舍只推进并保存最外层 `Flock`。它协调单栖位占用、昼夜、食盘、双扣、同伴进退与公开线索。互理过程中两只的 `Meeting` 成对互补，不能从中取一只作为独立鸟舍存档。
- `SetBridge` 会在跨台步行期间拒绝修改。更换装置 `ConfigurePuzzle`、更换外观 `SetToy` 和试验遮罩 `SetCover` 在任一鸟占用盒台时返回 false。双扣状态由占用者持有，离开后复位。
- `Memory.Recognized` 对应当前活动的经验表。其他外观的表保存在 `Boxes` 中。旧档混合证据单独留存在 `LegacyMixed`。总尝试及总取食计数分别用 `TotalAttempts`、`TotalRewards`，包含双扣。
- `Memory.Ear` 负责三种声音的习惯化及随后出现物件的预测。模仿单独使用 `Voice` 和 `SongLearning`。成长经历、伙伴交换和双扣经验分别保存在 `Life`、`Social` 和 `Problem`。
- `ClockTicks` 是当日模拟时刻，日界回绕。关窗和未激活的鸟舍暂停。自动光照从 06 时 30 分和 18 时 30 分开始渐变，手动选日夜时退出自动。

## 单鸟与实验

命名空间 `Qiyu.Core`，纯 .NET 10，无引擎或数据库依赖。单线程调用。渲染层只读 `sim.S`。宿主管理时钟、静音、存盘和回放。

```csharp
var sim = new Habitat(37UL, learning: true, stop: 0);
sim.Advance(seconds);
State s = sim.S;
string json = sim.Save();
Habitat restored = Habitat.Load(json);
Habitat control = sim.Fork(learning: false, forget: true);
```

- `seed` 默认 37。初始 `stop` 为 0 时由独立随机流选择。+1 表示向右可动，-1 表示向左可动。世界坐标 X 轴正向为右，长度单位 dm。世界真值仅用于观察和物理。
- `Advance` 输入秒数，累加不足 1/60 秒的尾数。可切换渲染帧率。关闭窗口后无需追算。用 `double` 传 1.0/60，避免长期单精度累计漂移。
- `Whistle()`、`Tap()`、`Offer()` 和 `SetNight(bool)` 传递声音、扰动、展示食盒、光照线索。具体反应由个体决定。切换光照保留手头需要完成的动作。
- `MoveFood()` 在两处碗位间搬动。鸟占用或正在飞往碗位时返回 false。`Reverse()` 仅在非操作、合盖时换挡，失败也返回 false。换挡不告知个体。
- `Fork(bool learning=true,bool forget=false)` 创建互不影响的副本。`learning=false` 冻结动作结果与抓握、食物收益预测，保留普通生活与观测计数。`forget` 清除各食盒方向、抓握、收益与组合动作的判断，保留累计次数和门闩经验。正式比较用相同初始档。

## 每帧姿态

`Time, Elapsed, Duration` 为秒，`Progress` 为本动作 [0,1]。地点 `Site` 含 `PerchA, PerchB, Box, FoodLeft, FoodRight, Water, Gate, Outside`。`Place` 是出发点，`Destination` 是落点，抵达后两者相同。`Food` 是实际碗位。

| Act | 驱动 |
|---|---|
| Idle, Look, Preen, Rest, Call, Inspect | 原地姿态，用 Progress。Inspect 是近看盒盖。 |
| Step | 仅在栖木。StepX 为当前偏移，范围 ±0.56。StepDistance 为本步有符号位移，StepProgress 为平滑进度。起点 = StepX − StepDistance × StepProgress。 |
| Fly | 地点间移动的统一动作。按 Mode 区分 Flight 飞行、Walk 迈步、Hop 短跃、Ladder 攀行。位置和朝向来自 Space。 |
| Peck, Drink, Reward | Reach 控制低头至食物或水。Reward 已开盖，在喙离开后回弹。 |
| Push | Direction 是 -1 或 +1，Reach 控制接近，BillX 是喙相对闭盖滑钮的横向目标。BillContact 是有效接触。单扣滑钮 X = 0.27 × Lid。双扣滑钮在 −0.34，门闩在 +0.34，行程为 0.176 × ActiveSlide。Displaced 的两位记录可见位移。 |

`Hunger, Thirst, Fatigue, Alert, Curiosity` 均在 [0,1]。`Night` 是手动或自动光照决定的暗期。`Serial` 是最近事件编号。`Events` 只保留最近 96 条，按 `Serial` 升序。宿主按编号消费新事件，读档时从已有编号继续。每条有 `Time, Kind, Text, Direction`。成功推动与取食分别计数。

`Memory` 中 `Left, Right, Grip, Yield` 各有后验预测 `Probability` 和累计原始 `Success, Blocked`。方向预测以握住为条件。滑脱单独更新握持。另有 `Attempts, Openings, Slips, Rewards, Visits, Whistles, PerchA, PerchB` 等累计值和 `KnownFood` 最近看见的碗位。全部随机流、动作内进度、近期事件与证据随版本化 JSON 保存。

`Memory.FirstOpening, FirstSlip, FirstBlock, LatestStroke, LatestReward, LatestReversal` 为可空的长期事件。LatestReversal 在以前曾滑开后首次向相反方向滑开时更新，人工操作按钮不会直接改写它。事件中 `Before, After` 在 open 和 blocked 时对应所选方向的可动概率，slip 时对应握稳概率。其他事件无需解释这两个值。

`S.RecentStrokes` 为最近 32 条诊断记录。包含实际挡板、期望行程 HorizonX、实际行程 LidX、是否握稳、操作时对左右和握持的预测、向右选择概率、经验更新后的三个预测。该列表不传给选择器。

更多细节见 [行为与学习设计](行为与学习设计.md) 和 [试验记录](../Trials/验收记录.md)。
