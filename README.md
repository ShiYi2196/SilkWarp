# SilkWarp · 丝之歌自由传送

适用于 Windows x64 上的 Steam 版《空洞骑士：丝之歌》，支持本篇和「悲恸之海」。在游戏中按 **F8** 打开地图，选择位置后按 **T** 或鼠标右键传送。

> 跨区传送可能提前触发剧情或自动存档。首次使用前请备份游戏存档。

## 安装

1. 在 [最新发布页](https://github.com/ShiYi2196/SilkWarp/releases/latest) 的 **Assets** 中下载 `SilkWarp-1.0.1-Windows-x64.zip`，完整解压。
2. 退出游戏，在 Steam 库中右键游戏，选「管理 → 浏览本地文件」。
3. 按下表复制文件，然后从 Steam 启动游戏。首次启动和游戏更新后，模组会根据本机游戏资源生成地图。按 **F8** 查看进度，完成后再按一次打开地图。

| 当前安装情况 | 要复制的文件 |
| --- | --- |
| 首次安装 BepInEx | 将压缩包内 `游戏目录` 下的全部内容复制到游戏根目录，确认 `winhttp.dll` 和 `Hollow Knight Silksong.exe` 在同一级。 |
| 已安装 BepInEx 5 | 仅将 `游戏目录/BepInEx/plugins/SilkWarp` 文件夹复制到游戏的 `BepInEx/plugins/` 下，保留现有加载器和其他模组。 |

## 地图操作

| 按键 | 操作 |
| --- | --- |
| `F8` / `Esc` | `F8` 打开或关闭地图，`Esc` 关闭地图 |
| 鼠标移动、左键拖动、方向键 | 选择或微调落点 |
| 鼠标右键 / `T` | 传送到金色十字标记的位置 |
| `Tab` / 空格 | 查看全图 / 回到当前位置 |
| 滚轮、中键拖动、`Shift` + 左键拖动 | 缩放或移动地图 |

青色方块表示当前位置，红色十字表示无法传送。过场、死亡或切换场景时，请等到可以操控角色再打开地图。部分独立房间和海域在主地图右侧。少数特殊场景仅支持房间内传送。

## 排查与卸载

- 在 `BepInEx/LogOutput.log` 中查找 `SilkWarp ready`。退出游戏后移走 `BepInEx/cache/SilkWarp`，下次启动会重建地图缓存。
- 退出游戏后移走 `BepInEx/plugins/SilkWarp` 即可卸载模组。其他模组可能仍需要 BepInEx。

## 从源码构建

安装 .NET SDK，准备游戏目录、BepInEx 5 以及发布包中的 `AssetsTools.NET.dll`。在项目根目录打开 PowerShell，将下面的示例路径换成本机游戏目录。

```powershell
dotnet build SilkWarp.csproj -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\Hollow Knight Silksong"
```

`BepDir` 默认为游戏目录下的 `BepInEx`，`AssetsDir` 默认为 `BepDir` 下的 `plugins/SilkWarp`。如依赖在其他位置，可通过 `-p:BepDir` 和 `-p:AssetsDir` 指定。构建产物为 `bin/Release/netstandard2.1/SilkWarp.dll`。退出游戏后将它放到 `BepInEx/plugins/SilkWarp/`，同目录保留 `AssetsTools.NET.dll` 和许可文件。

## 来源与许可

- 地形提取、布局与编码改编自 GHideInM 的 [Silksong Collectible Map v2.2.2](https://github.com/ghideinm/silksong_collectible_map/tree/v2.2.2)，许可见 [LICENSE-map.txt](LICENSE-map.txt)。
- 发布包随附 [BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6)、[UnityDoorstop 4.6.0](https://github.com/NeighTools/UnityDoorstop/tree/v4.6.0) 和 [AssetsTools.NET](https://github.com/nesrak1/AssetsTools.NET)。相关许可见压缩包中的 `许可` 与 `游戏目录/BepInEx/plugins/SilkWarp` 文件夹。
