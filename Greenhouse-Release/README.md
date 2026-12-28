# 诺文斯克温室 · Norvinsk Greenhouse 0.10.5「安家」

[English](README-en.md) · Windows 单人 SPT 5.0.0 · EFT 1.3.5.1-48982

在健身区后面建一间温室。从两格土床开始，最后可以同时经营四格土床、两组水培架和一座繁育实验台。九种作物可留种，营养部能做七道家常菜，八条物物交换把收成换成下一场战局的补给。

**无需第三方前置模组。** 使用 SPT 自带组件，保留原存档依赖的其他模组。适用于 Windows 单人 SPT 5.0.0 和 EFT 1.3.5.1-48982。尚未验证其他版本、联机或改造过的藏身处。温室界面、操作提示和物品支持中文、英文和俄文。界面跟随游戏语言，其他语言回退英文。

## 首次安装

1. 正常退出游戏、SPT 启动器和服务端。确认目标文件夹中同时有 `EscapeFromTarkov.exe`、`BepInEx`、`SPT_Runtime`。备份整个 `SPT_Runtime\user\profiles` 到游戏目录外，保存好你自己的模组配置。不要把存档和备份发给别人。
2. 先将 ZIP 完整解压到一个独立的空文件夹。对照 ZIP 旁的 `.sha256` 校验下载文件。解压后顶层应有下表的三个目录。若有旧版、改房间的模组或重复 DLL，先看兼容性说明。
3. 选择下面一种方法安装。客户端和服务端必须同版本、一起安装。首次进入无需重建角色。

| 包内相对位置 | 内容 |
|---|---|
| `BepInEx\plugins\NorvinskGreenhouse\` | NorvinskGreenhouse.dll、JRS-LICENSE.txt、Resources\Surfaces 下的 75 张贴图、Resources\Crops 下的 254 个植株模型和 4 张贴图 |
| `SPT_Runtime\user\mods\Norvinsk-Harvest\` | Norvinsk.Harvest.dll 和两份 JSON 设置 |
| `NorvinskGreenhouse\` | 中英文说明、授权文件、Runtime.sha256 运行文件清单和可选工具 |

### 使用可选工具安装

在**解压目录**打开 Windows PowerShell 5.1 或 PowerShell 7。把示例中的 D:\SPT 换成目标根目录。每一步成功后再执行下一步。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Manage.ps1 -Action Check -SptRoot "D:\SPT"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Manage.ps1 -Action Install -SptRoot "D:\SPT"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Manage.ps1 -Action Verify -SptRoot "D:\SPT"
```

Check 只读核对版本、双端文件和已知冲突。Install 仅用于全新安装，会再次核对目标、备份 profiles（包括其子目录）、逐文件校验，再把三组文件移入游戏。备份在游戏根目录 `NorvinskGreenhouse-Backups\Install-日期时间-编号\profiles`。没有原存档目录时会留下说明文件。Verify 可在安装后反复使用，允许用户更改两份 JSON。不处理链接目录，不覆盖旧版。工具返回非零时先排查原因。

### 手动安装

若系统阻止脚本，可手动备份后把上表三组目录按原层级合并到 SPT 根目录。保留现有目录中的其他文件，不要替换整个 BepInEx 或 SPT_Runtime。遇到同名文件先停下检查。最终 DLL 路径应与上表一致，避免嵌套同名目录。手动复制不会自动备份。

## 启动与建造

先运行本套 SPT 的服务端，等到启动完成，再用同一套启动器进游戏。服务端应有 `[Norvinsk Greenhouse] Server 0.10.5 loaded`。客户端 `BepInEx\LogOutput.log` 应有 `Norvinsk Greenhouse 0.10.5 | EFT 48982` 和 `Greenhouse item icons loaded: 38`。只看到一端的加载信息时请退出，先补齐安装。

**看不到芽苗图标时先查易碎墙。** 在藏身处完成原版拆墙并验收最后阶段，房间达到第 6 阶段后，查看健身区旁的「温室」入口。已建健身区仍可能有待验收的拆墙工程。新温室从 00 级开始。点图标或底栏进入，点「建造」或「升级」查看库存和需求，在原版上交窗口确认。确认后工具也会消耗。

| 目标 | 设施门槛 | 现实时间 | 新增功能 |
|---|---|---:|---|
| 01 | 易碎墙 6、健身区 1、发电机 1、营养部 1 | 1 小时 | 01A、01B 土床，七种土培作物 |
| 02 | 温室 1、工作台 2、集水器 2 | 4 小时 | 02A、02B 土床 |
| 03 | 温室 2、发电机 2、照明 3、医疗站 2、营养部 2 | 12 小时 | 水培生菜、迷你黄瓜、种料繁育 |

- **01**　一套工具 ×1、金属零件 ×3、螺栓 ×3、螺母 ×3、电灯泡 ×2、波纹软管 ×2、管道胶带 ×1。
- **02**　电动马达 ×1、压力表 ×1、波纹软管 ×4、相位控制继电器 ×3、电线 ×5、一套工具 ×1、Xenomorph 发泡密封胶 ×1。
- **03**　军用电缆 ×2、印制电路板 ×4、硅胶管 ×4、紫外线灯泡 ×4、供电单元 ×2、医疗工具 ×3、技术指导文件 ×1、模拟温度计 ×1。

施工离线计时，无需开电。完工后打开藏身处验收。升级期间可切回「种植」使用原有床位。

### 播种与做饭

在温室顶部的下拉菜单里选择空闲土床。种植列表左侧的编号会随之更新。也可以在第一人称靠近温室门按 F8，面对已启用的种植箱按游戏交互键。

生长与实验台繁育需要供电。野格出售种料和耗材。播种时准备一满瓶 0.6 升水，土培用肥料土包，水培用营养液。成熟时可采收或留种。

**取籽**　1 级营养部就能用一盒樱桃番茄或一份迷你黄瓜换取对应种子 5 包。温室升到 3 级后，实验台可繁育全部 9 种作物。番茄和黄瓜在两处的产量相同，基础耗时都是 5 分钟。两处取籽都只收普通鲜品，土豆须用生的。

**做菜**　营养部优先用普通蔬菜，缺少时可用同种精选品。两种品质能混搭，制作时间和成品数量相同。

**诺文斯克红菜汤**在 3 级营养部制作。甜菜、卷心菜、莳萝和小罐炖牛肉各一份，基础用时 40 分钟，每锅 3 份。

## 设置与兼容性

### 客户端画质

首次启动后，在 `BepInEx\config\com.elespine233.norvinskgreenhouse.cfg` 的 `[Performance]` 下调整 `Graphics`。关闭游戏后编辑，重新启动客户端生效。只影响本模组。

- `Auto`（默认）在识别到显存不超过 4096 MB 或内存不超过 16384 MB 时使用低配档。两个数值都未知时使用完整档。
- `Low` 将 36 张大尺寸表面贴图的宽高各减半，简化作物曲面，使用已有的低细节紧固件模型。标牌、物品图标、食物预览和手持食物保留原清晰度。
- `Full` 保留原始细节。两档都会分帧加载，进入藏身处时作物可能依次出现。物品模型按需加载，闲置缓存约 20 秒后清理。

植株模型在打包时生成。进入温室时，客户端只读取当前画质、床位和生长阶段需要的模型。同种作物处于相同阶段时，低配档的对角土床可共享模型，最后一个床位用完就释放。请保留 `Resources\Crops` 下的两套画质文件，切换档位时不需要重装。

卸载工具会保留此画质配置。若要清除偏好，可在退出游戏后单独移走上述 `.cfg` 文件。

### 服务端选项

配置位于服务端 DLL 旁。停服后修改，保存为 UTF-8 JSON，重启生效。保留字段名和大小写。

- `Harvest-market.json` 的 `ProtectVanillaFive` 默认 true。保护硅基光电集成电路教材、先进电子材料教材、GPS 信号放大单元、直流变压器、微控制器电路板的原版跳蚤禁售，保留商人兑换与任务条件。与 UltimateFlea 同用时检查服务端日志 `Vanilla flea restrictions 5/5 active`。无需编辑其交易池。设为 false 时这五项服从当前其他模组与原版配置。无论该开关如何，温室鲜食和料理仍由玩家供应。
- `G02-loot.json` 的 `Enabled` 默认 true。口粮箱、技术箱、工具箱、旅行袋默认分别为 250、150、100、25 ppm，取值为 0 到 1000000 的整数。G-02 只在选择它的土培当茬额外消耗一包，普通水肥照付。生长时间减半，鲜菜翻倍，留种数量不变。
- **Hideout Extensions** 的健身区后墙和通道与温室重叠。安装检查会拦截，客户端检测到已知冲突会停用温室场景。调整加载顺序不能腾出空间。请使用分开的游戏副本。已检查的 Hideout Extensions 1.4.0 / 1.5.1、Hideout Interiors 1.0.0 / 1.2.0 和 K9 Companion 1.5.2 均面向 SPT 4.1.x，其中 K9 还依赖扩建。这里的 Hideout Interiors 与 BrighterInteriors 是不同模组。
- 重复安装、仅装一端、改动原版墙体或版本不匹配都可能影响加载。检测仅覆盖已知情况。若出现警告，请先关游戏，核对版本、日志、房间模组和文件清单。温室按安装位置读取资源，用本机游戏数据在内存中生成门洞，不写入原版场景文件。
- **从旧版升级**时先退出游戏、启动器和服务端，备份所有存档与设置。把旧温室客户端、服务端和说明目录一起移到游戏目录外，再按上面的步骤整套安装。早期客户端目录可能名为 `GreenhouseLab`。安装完成后按需迁回两份 JSON 的设置，确认两端版本一致再进游戏。
- 0.10.3 统一了两端的模组标识。旧档中的物品、床位和订单沿用原有编号。0.9 留下的在制、待领、续茬和繁育订单可继承所需的最低温室等级，仅持有物品不会解锁设施。

## 连接与存档

温室通过 SPT 自带连接向你选择的单人服务端发送请求。专用接口 `/norvinsk/bed01` 传递操作、床位、面板开关、配方编号和开工时间。服务端根据游戏会话返回设施进度、供电、水培条件、收成、繁育状态和相关库存数量。建造、物资交付、生产、领取和交易使用 SPT 原有流程。温室进度保存在角色存档中。

该连接用于同步温室，无法单独关闭。模组不向外部服务器发送数据，无统计上报、自动更新或额外下载。可选工具只在本机检查文件、备份和安装或移出模组。

## 安全卸载与回退

**只要存档还依赖温室，就保留成套模组。** 仅清空仓库无法清除邮件、交易、施工和历史记录。工具不会改档或清理进度。

1. 关闭游戏、启动器和服务端，把当前 profiles 整体另存。进游戏根目录打开 PowerShell，先做只读检查。
2. `Check-Saves.ps1` 只扫描本机 `SPT_Runtime\user\profiles` 顶层 JSON。退出码 0 表示未发现已知记录，1 表示有记录，2 表示未能完成检查（包括空目录）。它无法检查其他目录、历史备份或云端副本。检测到记录或无法核对时，自动卸载会停止。
3. 只有确认所有角色都不再依赖温室时才运行 Uninstall。工具会再次检查、备份并将两端一起移到 `NorvinskGreenhouse-Backups\Uninstall-日期时间-编号\retired`，保留说明与备份。手动卸载需做同样检查并成套移出表中的两个运行目录。再次安装前将旧说明目录也移出。不要删除其他模组。
4. 若要回到安装前，停服并保留当前完整副本，再将安装前整套 profiles 复制回原位置，避免与新存档合并，配套恢复当时的模组与设置。确认备份来自未安装温室的状态，再检查和移出温室。**这会回退所有角色在备份之后的进度。** 若想保留后续进度，请继续使用温室和当前存档。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Check-Saves.ps1
# 仅在检查通过且已确认备份后执行下一行
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Manage.ps1 -Action Uninstall
```

## 制作与许可

Norvinsk Greenhouse · Forge 用户 [Elespine233](https://sp-mod.com/user/121682/elespine233)

原创代码采用 [MITNC-1.0](LICENSE.md)，美术和文案保留原有权利。总览交互参考了 JRS 的 K9 Companion，请保留客户端目录中的 `JRS-LICENSE.txt`。详细范围见[署名与许可说明](NOTICES.md)。安装包不含游戏本体、SPT、其他模组安装包、存档或登录信息。
