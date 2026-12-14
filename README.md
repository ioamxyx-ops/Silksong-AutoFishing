# Silksong AutoFishing · 丝之歌自动钓鱼助手

**2.1.0** · Windows Steam · BepInEx 5 · 中文界面 / Chinese UI

装备鱼竿，站在岸边按 **F8**。插件会抛竿、等鱼上钩、收线，再拾取本竿钓到的普通鱼。想知道还缺哪几种鱼，按 **F10**。

Equip the Linecaster, face the water and press **F8** to cast, reel in and collect ordinary catches. Press **F10** to see which fish are missing at your spot. English instructions follow the screenshot.

[下载 / Downloads](https://github.com/ioamxyx-ops/Silksong-AutoFishing/releases) · [构建 / Build](BUILD.md) · [更新 / Changes](CHANGELOG.md)

## 安装和使用

1. 使用模组管理器安装时，启动已启用插件的配置即可。手动安装时，先装 [BepInExPack for Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)，退出游戏，将 AutoFishing.dll 放进游戏目录的 **BepInEx/plugins**。同一配置只留一个版本。
2. 在长椅装备鱼竿，面朝可钓鱼的水面站稳。按 **F9** 选择「休闲」，确认勾选「自动拾取本竿普通鱼」，再按 **F8**。看到左上角抛竿计数增加就表示已开始。
3. **F8** 再按一次停止。普通鱼已上钩并启用自动拾取时，会等本竿结束，再按一次可立即停止。等入包数更新再切出游戏或移动。已落地的旧鱼需要手动捡。收线数包含垃圾等钓获，入包数只统计已确认的普通鱼。
4. **F10** 显示已收集鱼种、当前鱼池和缺失清单。换点后先抛一竿。插件依据背包和上交记录判断收集进度。

| F9 预设 | 行为 |
| --- | --- |
| 休闲 | 保留原版选鱼概率，自动收线和重抛 |
| 效率 | 额外开启快速咬钩、快速收线、过滤垃圾和 2 倍操作速度 |
| 毕业 | 额外开启全地图候选、优先缺失鱼种、忽略选鱼饵种和集齐停机 |

**只补本地鱼种**时，选休闲，开启「优先未收集鱼种」和「可选鱼种集齐后停止」，保持全地图和忽略鱼饵关闭。预设不会改变后台运行与自动拾取开关。

## 指定鱼种和数量

先选预设，再打开 **F9 → 鱼种与数量**。例如要钓 3 条同种鱼，搜索并选中鱼名，按「不限」清零，再按三次「+1」，最后按 **F8**。只有目标鱼实际入包才计数。选「任意普通鱼」可按总数停止，数量设为「不限」则不按数量停止。重新选择预设会清除鱼种和数量目标。

指定鱼种后优先于补图鉴。若选鱼时发现鱼池或鱼饵不匹配，插件会保留本竿原结果并在本竿结束后停止。特殊钓获保留原逻辑。**F9 → 本轮统计** 可查看各鱼种数量和耗时。

**验证范围** 2.1.0 已使用 Steam Windows Build 27374781 编译并通过离线测试，实机换回普通鱼饵后已确认连续两次入包。若长时间不咬钩，先换回普通鱼饵再试。指定鱼种和定量停机仅做了离线测试。以下截图和实测数据来自 **2.0.2**。在 Steam Windows Build 27278562、BepInEx 5.4.23.4 的 Bay Town 实测中，日志记录的 30 条普通鱼都已入包。快速咬钩有时仍要等待。全地图模式可能让你提前取得其他地区的鱼，启用前建议备份存档。它不能保证一个钓点钓齐所有鱼。卸载插件后，已保存的鱼获仍会保留。

![2.0.2 Bay Town 实机截图 / In-game settings and fishing log](gameplay.png)

## English quick start

Install with a mod manager or install [BepInExPack for Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/) and copy **AutoFishing.dll** into **BepInEx/plugins** with the game closed. Keep only one copy.

- **F8** starts or stops fishing. Equip the Linecaster at a bench and stand still facing fishable water. Wait for the bag count to update before moving or switching windows. Older drops require manual pickup.
- **F9** opens settings. From left to right, the presets are **休闲** (normal fish selection), **效率** (faster bites and reeling, junk filtering and 2× speed) and **毕业** (adds a global pool, missing species priority, relaxed lure selection and auto-stop). The first checkbox controls automatic pickup.
- **F10** opens the collection tracker. Cast once at a new spot to identify the pool. The HUD counts casts, successful reels, confirmed ordinary fish pickups and new species, in that order.

For local collection, choose **休闲** and enable **优先未收集鱼种** and **可选鱼种集齐后停止**. Leave **全地图候选池** and **忽略选鱼时的鱼饵要求** off.

Choose a preset first. Under **F9 → 鱼种与数量**, search for a fish or select **任意普通鱼** for any ordinary fish. Use the number buttons to set a quota or **不限** to remove it. Only confirmed pickups of matching fish count. Presets clear the target and quota. A pool or lure mismatch keeps the original catch and stops the loop after the cast. Press **F8** again during a pending pickup to force a stop. **本轮统计** shows session totals.

**Verification.** 2.1.0 was compiled against Windows Steam build 27374781 and passed offline checks. Two consecutive catches were confirmed in-game after switching to basic bait. If nothing bites, try basic bait first. Species targeting and quotas were tested offline only. The screenshot and in-game results refer to 2.0.2. A Windows Steam test at Bay Town confirmed 30 ordinary fish pickups on build 27278562 with BepInEx 5.4.23.4. Fast bites can still take time. Global selection may unlock fish from other regions early. Back up your save before using it. Water, quest and special catch conditions still apply. Removing the DLL leaves saved catches intact.

## 排查与反馈 / Troubleshooting

- 默认切出会停止。允许后台运行时，游戏暂停仍会中断操作。Switching windows stops the loop by default. Background mode cannot override a paused game.
- 配置 / Config file — BepInEx/config/local.silksong.autofishing.cfg
- 日志 / Log — BepInEx/LogOutput.log. Look for AutoFishing 2.1.0 ready and fish selection patch. If pickup times out, collect the drop manually before leaving.
- [提交问题 / Report an issue](https://github.com/ioamxyx-ops/Silksong-AutoFishing/issues) — 附上游戏版本、钓点、预设和已去除个人信息的相关日志行。Include your game build, location, preset and relevant redacted log lines.

Unofficial community mod. MIT covers the original plugin code and icon. Game imagery and trademarks belong to their respective owners. 本插件为非官方作品，游戏画面及商标归各自权利人所有。

