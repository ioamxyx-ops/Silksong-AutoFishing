# 2.1.0 · 2026-12-14

新增鱼种搜索、按入包数量停机和本轮统计。F8 可等待当前拾取结束，再按一次立即停止。增加游戏接口检查和鱼饵不匹配提示。保留 2.0.2 的配置文件，默认不限鱼种和数量。已在 Windows Steam Build 27374781 编译和离线测试，实机换回普通鱼饵后确认连续两次入包。长时间不咬钩时请先尝试普通鱼饵。指定鱼种与定量停机仅做了离线测试。

Adds species search, confirmed pickup quotas, session statistics, graceful stopping, compatibility checks and lure mismatch messages. Existing configurations default to unrestricted fishing. Built and tested offline against Windows Steam build 27374781. Two consecutive pickups were confirmed in-game after switching to basic bait. If nothing bites, try basic bait first. Species targeting and quotas were tested offline only.

# 2.0.2 · 2026-12-12

首次正式发布。自动拾取会跟踪每次抛竿产生的普通鱼，并根据背包数量变化确认入包。已在 Windows Steam 版 Bay Town 实测连续拾取。快速咬钩仍会播放动画。启用跨区域选鱼前建议备份存档。

First stable release. Auto-pickup tracks each new catch and confirms that the inventory count increased. Consecutive pickups were tested at Bay Town on Windows Steam. Catch animations still play. Back up your save before enabling cross-region selection.
