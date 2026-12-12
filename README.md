# Armada · 丝之歌舰队连战

Armada 一个 BepInEx 插件。使用当前存档的纹章和工具，直接挑战进入海盗船前的舰队连战（`Bay_Armada`）。

# 正常游玩看前3个就行，如果你喜欢并且期待新的mod，可以进企鹅 1137604826

## 安装 v0.4.2

1. 关闭游戏，确认已安装 BepInEx 5。开发测试环境为 Windows、Steam 版游戏和 BepInEx 5.4.23.5。
2. [下载 ZIP 压缩包（推荐）](https://github.com/chqx520/SilkSong-mod-Armada/archive/refs/heads/main.zip)，解压后打开 `dist` 文件夹，只将 `BeastflyPractice.dll` 放入游戏目录下的 `BepInEx/plugins/`。升级时替换同名文件即可。也可以[直接下载 DLL](https://raw.githubusercontent.com/chqx520/SilkSong-mod-Armada/main/dist/BeastflyPractice.dll)。
3. 启动游戏，打开「选项 → Armada」查看或修改快捷键。

**请先备份存档。** 玩任何游戏或使用任何mod都应有这个习惯，除非你觉得自己不需要承担存档可能损坏的风险。插件会在练习期间拦截保存和成就调用，并用内存快照恢复角色和房间数据。尚未完整验证钢魂、特殊剧情、成就和其他模组的兼容性。

## 使用

| 默认按键 | 操作 |
| --- | --- |
| F6 | 在普通房间站稳后进入练习 |
| F7 | 请求返回原房间和站位。切场期间会等待 |
| F8 | 在练习外打开快捷改键面板 |

受到致命伤或前往下一个房间会请求结束练习。回程会重新加载原房间，敌人和临时平台可能发生变化。请选择稳定地面作为起点。

快捷键保存在 `BepInEx/config/local.silksong.beastflypractice.cfg`。卸载时关闭游戏并移出插件 DLL。

## 练习期间的调整

- 临时启用潜航器，补齐冲刺、滑翔、飞针冲刺和二段跳。
- 没有丝之心时临时补一颗。若此时灵丝为零，补一格灵丝。
- 满级织针按强化 2 计算普通攻击，使用织针强化数值的法术按强化 3 计算。其他强化等级不变。
- 返回时从快照恢复原有能力、装备和物品数量。

## 从源码构建

需要 Windows PowerShell 或 PowerShell、.NET Framework 4 的 C# 编译器，以及已安装 BepInEx 5 的游戏。仓库不包含游戏程序集或依赖库。请在项目根目录执行以下命令，按实际安装位置修改路径。

```powershell
.\build.ps1 -GameDir 'D:\Steam\steamapps\common\Hollow Knight Silksong'
.\test.ps1
```

构建结果为根目录下的 `BeastflyPractice.dll`。`test.ps1` 使用模拟数据测试快照恢复、能力和伤害规则，不会启动游戏或读取真实存档。
