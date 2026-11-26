# Torpedo Visuals

Nuclear Option 的 BepInEx 5 插件：给 [Torpedo 模组](https://github.com/SonPamungkas/torpedo)（`neutral.torpedo` 1.1.2）
的四枚鱼雷换上专属的模型、贴图和武器图标。

原模组没有美术资源，四枚鱼雷借用的是原版导弹的模型。本插件在游戏运行时把借来的导弹弹体换成鱼雷模型：

| 鱼雷 | 类型 | 原先借用的模型 |
|---|---|---|
| Type-88 'Lemon' | 轻型鱼雷 | AGM-99（`AShM2`） |
| SCT-350 'Mako' | 中型超空泡鱼雷 | AShM-300（`AShM1`） |
| HT-200 'Hammerhead' | 重型鱼雷 | ALCM-450（`CruiseMissile1`） |
| NT-2 'Megalodon' | 20 kt 核鱼雷 | ALND-4（`CruiseMissile20kt`） |

> 本仓库只包含插件源码。编译好的 DLL 和模型、贴图、图标等美术资源打包在
> [Releases](https://github.com/worldfish5212-design/NuclearOption-TorpedoVisuals/releases) 的 `TorpedoVisuals.zip` 里。

## 功能

- 替换飞行中的鱼雷和各种挂架上的弹体网格与材质，隐藏原版的弹翼、尾翼和助推器
- 材质克隆自原版 `Universal Render Pipeline/Lit` 导弹材质，只换贴图，光照与原版武器一致
- 发射后螺旋桨 / 泵喷转子会旋转，尾焰挪到鱼雷尾部
- 替换四枚鱼雷的武器图标
- 只改外观：碰撞体、弹道、伤害、网络同步都不变，也不改动 Torpedo 模组的任何文件。
  纯客户端，联机时没装的人看到的仍是原版导弹模型

## 工作原理

Torpedo 模组在 `Encyclopedia.AfterLoad` 里克隆原版导弹预制体（`TorpedoFast`、`TorpedoLight`、`TorpedoBig`、`Torpedo20kt`）及其挂架。
本插件用 Harmony 排在它之后执行，找到这些克隆体，换掉弹体网格和材质；挂架上的弹体整体上移一段，让吊耳贴住挂架。
`Hardpoint.SpawnMount` 和 `Missile.Awake` 上另有兜底补丁，处理之后才生成的挂架和鱼雷。

## 文件

| 文件 | 内容 |
|---|---|
| `TorpedoVisualsPlugin.cs` | 插件主体：读取资源、替换模型和图标、Harmony 补丁 |
| `PreviewDumper.cs` | 调试工具：用游戏自己的渲染器把鱼雷与原版导弹、挂架并排渲染成 PNG |
| `build.ps1` | 编译脚本 |

## 编译

需要 Windows 自带的 .NET Framework C# 编译器（`csc.exe`，代码按 C# 5 编写），以及装好 BepInEx 5 的游戏：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -GameDir "<Nuclear Option 安装目录>" -OutDir "<输出目录>"
```

`-GameDir` 默认是 Steam 的默认安装位置；`-OutDir` 默认是脚本上一级目录里的 `dist\TorpedoVisuals`。

## 安装

前置：BepInEx 5 和 Torpedo 模组。从 [Releases](https://github.com/worldfish5212-design/NuclearOption-TorpedoVisuals/releases/latest)
下载 `TorpedoVisuals.zip`，解压到 `BepInEx\plugins\TorpedoVisuals\`，得到下面的结构：

```
Nuclear Option\BepInEx\plugins\TorpedoVisuals\
├─ TorpedoVisuals.dll
└─ assets\
   ├─ <名称>.tmesh          网格（格式见 TorpedoVisualsPlugin.cs 里的 LoadMeshes）
   ├─ <名称>_albedo.png     颜色贴图
   ├─ <名称>_normal.png     法线贴图
   ├─ <名称>_mask.png       遮罩：R 金属度，G 环境光遮蔽，A 光滑度
   └─ <名称>_icon.png       武器图标（可选）
```

`<名称>` 为 `lemon`、`mako`、`hammerhead`、`megalodon`。某一枚鱼雷的资源缺失时，它保持原版导弹模型，日志里会写明原因。
删除 `BepInEx\plugins\TorpedoVisuals` 文件夹即可卸载。

## 设置

配置文件是 `BepInEx\config\torpedo.visuals.models.cfg`，首次运行后生成：

| 项 | 默认 | 作用 |
|---|---|---|
| `General.Enabled` | true | 关掉后鱼雷恢复使用原版导弹模型 |
| `General.CompressTextures` | true | 加载时把颜色和遮罩贴图压缩成 DXT5，省显存；关掉后贴图上的模板字最清晰 |
| `General.ReplaceWeaponIcons` | true | 替换四枚鱼雷的武器图标 |
| `General.SpinRotors` | true | 发射后转子旋转 |
| `Debug.Verbose` | false | 在日志里列出每一个被替换的对象 |
| `Debug.DumpPreview` | false | 进游戏后渲染鱼雷与原版导弹、挂架的对比图，存到插件的 `preview` 文件夹 |
| `Debug.QuitAfterPreview` | false | 配合上一项，渲染完自动退出游戏 |

## 致谢

- 原模组：[SonPamungkas/torpedo](https://github.com/SonPamungkas/torpedo)
- 制作：Claude Fable 5.2（插件、模型与贴图）

## 许可

插件源码以 [MIT 许可](LICENSE) 发布。Release 压缩包里的美术资源不受此许可覆盖。

## English

A client-side BepInEx 5 plugin for Nuclear Option. It gives the four torpedoes of the
[Torpedo mod](https://github.com/SonPamungkas/torpedo) their own models, textures and weapon icons instead of the
stock missile models they borrow; gameplay, colliders and networking are untouched.
This repository holds the plugin source only; the built DLL and the model and texture assets are in
`TorpedoVisuals.zip` on the [Releases](https://github.com/worldfish5212-design/NuclearOption-TorpedoVisuals/releases) page.
To install, unzip it into `BepInEx\plugins\TorpedoVisuals\` (requires BepInEx 5 and the Torpedo mod).
To build the DLL yourself, run `build.ps1` (Windows' built-in .NET Framework `csc.exe` and a game install with BepInEx 5).
The plugin source is released under the [MIT License](LICENSE); the art assets in the release package are not covered by it.
