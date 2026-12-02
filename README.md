# 百变桌宠 (DeskPetHub)

> **私有自用项目**：本项目包含个人/好友定制 Q 版形象及衍生桌面宠物素材，仅供个人与好友私下娱乐使用，请保持仓库为 **Private**，切勿公开发布或用于商业用途。

一款基于 **.NET 8 + WPF** 打造的 Windows 原生透明桌面打字 & 鼠标交互桌宠，内置 **3 大主题、9 位角色、3 套三人同屏彩蛋模式**，配备卡片式独立选项界面与手绘闭眼休眠立绘。

---

## 功能特色

- **3 大主题 · 9 位角色 · 三人同屏**
  - **《猫和老鼠》**：杰瑞 / 汤姆 / 史派克 / 三人同屏（奶酪道具 + 汤姆偷袭 → 史派克怒吼 `GRRR!!` → 杰瑞大笑联动剧场）
  - **好友三人**：`lyx` / `gyn` / `msy` / 三人同屏（手绘水彩 Q 版画风 + 珍珠奶茶道具 + 比耶/眨眼嘟嘴欢呼彩蛋）
  - **《哈利·波特》**：哈利 / 赫敏 / 德拉科 / 三人同屏（金色飞贼道具 + `LUMOS!` 魔杖星光彩蛋）
- **实时键鼠联动**
  - 打字时对应侧小手随按键节奏快速敲击键盘并弹出键帽高亮与火花；移动或点击鼠标时另一只手贴合鼠标同步滑行并触发点击波纹。
  - 实时眼球追踪鼠标光标，点击角色可互动戳一戳。
- **纯手绘专属闭眼休眠立绘**
  - 全部 9 位角色均拥有单独绘制的 512×512 透明底闭眼立绘（零动态矢量眼皮叠加），闲置自动进入呼吸休眠并飘出 `Zzz`。
- **无干扰桌面体验与卡片式选项界面**
  - 主舞台无顶部按钮条，仅右上角提供轻量化悬停 `⚙` 齿轮按钮（鼠标移开后滞留约 3 秒不误消失），支持右键桌宠、托盘菜单或快捷键打开统一选项窗口。

---

## 效果预览

| 选项界面 | 好友三人休眠 | 哈利波特三人休眠 | 猫和老鼠三人休眠 |
| :---: | :---: | :---: | :---: |
| ![选项界面](qa_previews/preview_08_settings_ui.png) | ![好友三人休眠](qa_previews/preview_09_sleep_fr.png) | ![哈利波特休眠](qa_previews/preview_10_sleep_hp.png) | ![猫和老鼠休眠](qa_previews/preview_11_sleep_tj.png) |

---

## 快捷操作

- **左键拖动**：自由摆放桌宠位置（自动记忆）
- **左键轻点角色**：戳一戳互动
- **右键桌宠 / 悬停右上角 `⚙` / `Ctrl + Alt + O`**：打开统一选项界面
- **`Ctrl + 滚轮`**：快捷缩放大小
- **`Ctrl + Alt + M`**：当前主题下快速轮换单人 / 三人同屏
- **`Ctrl + Alt + P`**：一键开关鼠标穿透（穿透模式下可通过托盘图标或此快捷键恢复）

---

## 本地构建与打包

需要 Windows 10/11 与 **.NET 8 SDK**（仅构建需要；发布后的独立版可直接免环境发给朋友双击运行）。

### 1. 构建轻量本地版（需本机已装 .NET 8 Desktop Runtime）

```powershell
dotnet publish DeskPetHub.csproj -c Release -r win-x64 --no-self-contained `
  -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist
```

### 2. 打包免依赖独立版（推荐发给朋友，无需装任何运行库）

```powershell
dotnet publish DeskPetHub.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false `
  -o dist-standalone
```

### 3. 无头渲染全部 QA 预览图

```powershell
.\dist\DeskPetHub.exe --render-preview .\qa_previews
```

---

## 目录结构

```text
desk-pet-hub/
├── Assets/
│   ├── Sprites/          # 51 张 512x512 透明底立绘（含 9 位角色专属手绘闭眼图）
│   ├── Avatars/          # 12 张圆形头像缩略图
│   └── app.ico           # 应用与托盘图标
├── Models/               # 主题、角色、动作与配置模型
├── Rendering/            # SpriteBank、眼眶/手部锚点元数据与 60FPS 舞台渲染器
├── Services/             # 全局键鼠钩子、透明置顶/穿透互操作与本地配置持久化
├── tools/                # Python 素材处理、去白边精修与导出脚本
├── qa_previews/          # 实机渲染预览图
├── MainWindow.xaml(.cs)  # 透明无边框桌宠主窗口与托盘管理
├── SettingsWindow.xaml(.cs) # 统一卡片式选项界面
└── DeskPetHub.csproj
```
