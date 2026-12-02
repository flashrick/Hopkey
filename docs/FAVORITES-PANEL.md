# 悬浮球 + 收藏面板 — UI 设计说明

> 样稿：[docs/mockups/favorites-panel.html](mockups/favorites-panel.html)（双击用 Edge/Chrome 打开，顶部可切换浅色/深色、网格大小、透明度）。
> 风格沿用「弧光键帽」（docs/UI-REDESIGN.md）。所有颜色都用 `ThemeManager.CreateDictionary` 里的现有画刷键，**不新增颜色**。
> 单位均为 DIP。

## 1. 三个窗口

| 窗口 | 作用 | 外框 |
|---|---|---|
| `FloatingBallWindow` | 桌面悬浮球 | 56×56 透明窗口，内画 44 圆球；`AllowsTransparency=True`（见 §7 风险 1） |
| `FavoritesPanelWindow`（大窗） | 收藏网格 | 同 Launcher：无边框、`Brush.WindowBg`、DWM 圆角 8 + `EnableShadow` + `PopupBorderColor`；Topmost、不进任务栏 |
| `FileTypeWindow`（小窗） | 类型筛选 | 同上外框；`Owner = 大窗`；`WS_EX_NOACTIVATE`（点击不抢焦点，键盘焦点始终在大窗） |

**类型窗放在大窗左侧**，顶边对齐，间距 8。理由：
1. 先选类型再看内容，符合从左到右的阅读顺序；设置窗口的导航也在左侧，用户已经熟悉。
2. 大窗右侧是网格滚动条。如果类型窗也放右边，两个“滚轮区域”会挨在一起：在网格上滚轮是翻页，在类型窗上滚轮是切类型，紧挨着容易滚错。
3. 悬浮球默认贴在屏幕右边缘，类型窗放左侧能离它远一点。

如果左侧空间不够（大窗左边距 < 148+8），类型窗改放到右侧。

## 2. 尺寸

**磁贴**：104×96，间距 6，圆角 8。图标 48，距磁贴顶 12。名称单行，字号 12.5，行高 18，左右内边距 8，位于图标下方 8。

**大窗**（不随内容变化，固定为 列×行 的大小；收藏数超过一页时出现滚动条）：
- 宽 = 列 × 110 + 20 → 4×3 为 460，5×3 为 570，6×4 为 680
- 高 = 行 × 102 + 94 → 3 行为 400，4 行为 502
- 组成：头部 52 + 网格区（行×96 + (行−1)×6 + 4）+ 下边距 10 + 底栏 34。网格区左边距 12，右侧留 10 给滚动条（沿用 Controls.xaml 的隐式 `ScrollBar` 样式）。
- 位置：在**鼠标所在显示器**的工作区内居中（大窗自身居中，类型窗挂在它外侧）。
- 列数 3–8、行数 2–6。如果算出来超出工作区的 90%，自动减少行数或列数。

**类型窗**：宽 148，高随内容，最多与大窗同高。组成：标题行 36（“类型”，`Font.Small` 11.5，`Brush.TextFaint`）+ 每项 32 + 底栏 30。

**悬浮球**：圆 44（窗口 56，留出阴影和放大的空间）。

## 3. 视觉（逐项对应现有资源）

### 大窗
- 头部：沿用 Launcher 的 `Brush.Aurora` 极光和顶部 `Brush.RimLight` 微光线。
  - 星标 `E735`（16，`Brush.Accent`）+ 标题「收藏」（`Font.Display` 15 SemiBold）+ 计数徽章（同 Launcher `BadgePill`：`Brush.AccentSoft` 底、`Brush.Accent` 字，10.5 SemiBold；筛选后显示「7 / 26」）。
  - 右侧依次是：
    - 筛选框：查询面板的缩小版，高 30、圆角 7，`Brush.Plate`/`Brush.PlateEdge`，唇边 1,1,1,2，左侧是 `Geo.HopArc`，占位文字「输入以筛选」。
    - 网格大小键帽按钮：`E80A` +「5 × 3」+ `E70D`。外观同筛选键帽（`Brush.KeyFace`/`Brush.KeyEdge`），按下时唇边上移。点击弹出 `Hk.ContextMenu`，可选 4×3 / 5×3 / 5×4 / 6×4 和「自定义…」，当前项用 `IsChecked` 样式。
    - 设置按钮 `E713`：同 QuickSwitch 的 `TbButton`。
- 磁贴：
  - 悬停：`Brush.Hover`。
  - 选中：`Brush.Selected`，底部居中一条 28×3 的 `Brush.Hop` 弧光条。弹出动画沿用 `SelPop`，改为 `ScaleX` 0.3→1，90ms。
  - 名称：`Brush.Text`。路径不存在时，图标和名称的透明度 0.45，右下角加 `E7BA` 角标（`Brush.Warning`）。
  - ToolTip：完整路径。
- 底栏：同 Launcher Row 4（高 34，`Brush.Footer`，顶部 1px `Brush.Divider`）。
  - 左侧显示选中项路径（`Font.Small` 11.5，`Brush.SubText`），打开后换成消息胶囊 `MessagePill`。
  - 右侧是键帽提示（`Hk.KeyTemplateSmall`），按优先级显示，放不下时从低到高隐藏：
    - Enter 打开、Esc 关闭（优先级 1）
    - Ctrl+Enter 打开位置（优先级 2）
    - Ctrl+Tab 切换类型（优先级 3）
    - ←↑↓→ 选择（优先级 4）
- 空状态：同 Launcher 的空状态，`Geo.HopArc` 46×30 +「暂无收藏」+ 一行提示「在搜索结果上按 Tab →「添加到收藏」，或把文件拖到悬浮球上」。此时不显示类型窗。

### 类型窗
- 背景 `Brush.WindowBg`，顶部有 `Brush.RimLight`。
- 每项：图标列 26（`Font.Icon` 14，`Brush.Accent`）+ 名称（13，`Brush.Text`）+ 右对齐计数（`Font.Numeric` 11，`Brush.TextFaint`）。
- 悬停 `Brush.Hover`。选中时 `Brush.Selected`，左侧 3×16 的 `Brush.HopV` 竖条（同 `Hk.MenuItem` 勾选态），计数改用 `Brush.Accent`。
- 底栏：`E8B0`「滚轮 / 点击切换」，`Font.Small` 11，`Brush.TextFaint`。
- 图标：全部 `E71D`、文件夹 `E8B7`、文档 `E8A5`、图片 `E8B9`、视频 `E714`、音频 `E8D6`、压缩包 `E7B8`、程序 `ECAA`、代码 `E943`、其他 `E712`。

### 悬浮球
- 外观是“圆形键帽”：面 `Brush.Plate`，1px `Brush.PlateEdge`，下方垫一个下移 2px 的 `PlateEdge` 圆作唇边。中间是 `Geo.HopArc`（22×14，`Brush.Hop`，旋转 −9°）。右上角是 16 圆的 `Brush.AccentFill` 角标，内有白色 `E735`。
- 各状态：
  - 常态：透明度 = 设置值。
  - 悬停：不透明，描边换成 2px `Brush.Hop`，放大 1.06（120ms），显示 ToolTip「收藏面板 Ctrl+Alt+F」。
  - 按下：下沉 2px，唇边消失。

### 菜单
悬浮球右键菜单用 `Hk.ContextMenu` + `Hk.MenuItem`（MinWidth 240）：

| 图标 | 项 | 说明 |
|---|---|---|
| `E734` | 打开收藏面板 | 右侧显示热键键帽 |
| — | 分隔线 | |
| `E706` | 透明度 | 下一行是 `Hk.SegmentHost` + `Hk.Segment`：100% / 80% / 60% / 40%。点选后菜单不关闭（`StaysOpenOnClick`） |
| `E90D` | 贴边隐藏 | 可勾选；勾选态用 `IsChecked` 样式，右侧加 `E73E` 对勾 |
| — | 分隔线 | |
| `E713` | 设置… | 打开设置窗口并定位到「收藏」页 |
| `E711` | 关闭悬浮球 | |

托盘菜单（`TrayIconService`）在「搜索」后面新增两项：
- `E734` 收藏面板
- `EA3A` 隐藏悬浮球：悬浮球关闭时变为 `EA3B` 显示悬浮球，写法同「暂停/恢复」切换文字和图标

## 4. 交互

**悬浮球**
- 左键单击：打开大窗；大窗已打开时，单击则关闭它。
- 按住拖动 ≥4px 算移动，不算单击。松手时距左右工作区边缘 ≤24 就吸附到该边。
- 勾选「贴边隐藏」后：吸附在边上的球，鼠标离开 800ms 后滑入，只露出约 20（150ms，CubicEase Out）；鼠标悬停时滑出。
- 只吸附左右两边（顶部会和最大化窗口的标题栏冲突，底部是任务栏）。
- 位置按「显示器设备名 + 吸附边 + 纵向比例」保存。显示器被拔掉时，回到主显示器右边缘的 40% 高度处。
- 前台是全屏程序或游戏时隐藏悬浮球（复用 `GameGuard` 的判断）。
- 右键：打开 §3 的菜单。
- 把文件拖到球上：加入收藏（可选，见 §8）。

**大窗**
- 方向键：在网格中移动选中，自动滚到可见位置。PgUp/PgDn 翻一页，Home/End 跳到首尾。
- Enter 打开；Ctrl+Enter 打开所在位置。
- Ctrl+Tab / Ctrl+Shift+Tab 切换类型（与 Launcher 的筛选键帽一致）。
- 直接打字会进入筛选框（按名称和别名匹配，支持拼音，复用 Launcher 的匹配器）。
- Esc：第一次清空筛选，第二次关闭。
- 失去焦点时关闭（同 Launcher）。打开文件后也关闭。
- 鼠标单击磁贴即打开（这是快速启动面板，悬停已经有高亮，不需要先选中）。右键弹出 Launcher 同款操作菜单（`ResultActions`，含「从收藏中移除」）。
- 滚轮在网格上：滚动网格，按行滚动。
- 长名称跑马灯：只对放不下的名称生效，在**悬停或选中**的磁贴上滚动。
  - 实现：`TextBlock` 放在 `ClipToBounds` 容器里，用 `TranslateTransform.X` 做 `DoubleAnimation`，速度约 30 DIP/s，开始前停 0.6s，两端各停约 12%，`AutoReverse` + `Forever`。
  - 容器加左右 8px 渐隐的 `OpacityMask`。
  - 空闲时名称用 `CharacterEllipsis` 截断。
  - 系统关闭了动画（`ClientAreaAnimation=false`）时不滚动。
- 打开动画：沿用 Launcher 的 110ms 淡入。关闭时不做动画。

**类型窗**
- 默认选中「全部」。只列出收藏里实际存在的类型，并显示各自数量。
- 点击即切换。
- 在类型窗上滚轮：每一格（Delta 累计到 120）移动一项，到两端停住，不循环。
- 切换类型后，网格回到顶部，选中第一项。
- 每次打开大窗都回到「全部」（可设置为记住上次的类型，见 §8）。

## 5. 设置项（`AppSettings` 新增 `FavoritesPanelSettings`）

| 字段 | 默认 | UI（设置 →「收藏」页新增分组「悬浮球与收藏面板」） |
|---|---|---|
| `BallEnabled` | `false`（见 §8） | 开关「显示桌面悬浮球」 |
| `BallOpacity` | `0.8` | 滑块 20%–100%，步进 5 |
| `BallDockToEdge` | `true` | 开关「贴边隐藏」 |
| `BallPosition` | 主显示器右边缘，40% 高度处 | 不在界面中显示（拖动时保存） |
| `Hotkey` | `Ctrl+Alt+F` | 热键录制框，复用现有控件；冲突时提示同 `Tray.HotkeyConflict` |
| `Columns` × `Rows` | `5` × `3` | 两个数字下拉框，范围 3–8 × 2–6 |

新增的本地化键（中文为默认语言）：
- `Fav.Title` 收藏
- `Fav.FilterPlaceholder` 输入以筛选
- `Fav.Types` 类型
- `Fav.WheelHint` 滚轮 / 点击切换
- `Fav.Empty`、`Fav.EmptyTip`（空状态文案）
- `Fav.Missing` 文件不存在
- `Fav.Type.*`（各类型名称）
- `Ball.Open` 打开收藏面板
- `Ball.Opacity` 透明度
- `Ball.Dock` 贴边隐藏
- `Ball.Close` 关闭悬浮球
- `Tray.Favorites` 收藏面板
- `Tray.ShowBall` / `Tray.HideBall`（显示/隐藏悬浮球）
- `Settings.Ball.*`（设置页文案）

## 6. 类型归类（按扩展名，不区分大小写）

- **文件夹**：目录，以及驱动器根目录。
- **文档**：doc docx docm rtf odt wps txt md pdf xps epub xls xlsx xlsm csv ods et ppt pptx odp dps one
- **图片**：png jpg jpeg gif bmp webp svg ico tif tiff heic heif avif psd raw cr2 nef
- **视频**：mp4 mkv avi mov wmv flv webm m4v ts m2ts rmvb 3gp
- **音频**：mp3 wav flac aac m4a ogg wma opus ape mid midi
- **压缩包**：zip rar 7z tar gz tgz bz2 xz zst cab iso
- **程序**：exe msi msix appx lnk url appref-ms com scr。`.lnk` 按目标归类：指向文件夹的归「文件夹」，指向 exe 的归「程序」，解析失败的归「程序」。
- **代码**：c h cpp hpp cc cs csproj sln java kt go rs py rb php js mjs ts tsx jsx vue html htm css scss less json xml yaml yml toml ini sql sh bat cmd ps1 psm1 lua swift dart r
- **其他**：以上都不是。路径不存在时，按扩展名照常归类。

归类表放在 `Hopkey.Core`（新增 `FileTypeClassifier`，纯函数，加自测）。类型窗的顺序固定为上面的顺序。

## 7. 风险

1. **悬浮球要用 `AllowsTransparency=True`**，这是唯一偏离 UI-REDESIGN §2 的地方。圆形窗口和可调透明度都需要分层窗口。球只有 56×56，几乎不重绘，性能代价可以忽略。大窗和小窗仍然按 DWM 方案做，不用分层窗口。
2. **两个窗口的焦点。** 小窗必须设 `WS_EX_NOACTIVATE`。另外，大窗的 `Deactivated` → 隐藏逻辑要忽略“焦点切到自己的 Owned 窗口”这种情况，否则点击类型窗会把面板关掉。备选方案：把类型列做成大窗内的左栏（单 HWND，最稳），代价是视觉上不再是“旁边的小窗”。
3. **48px 图标。** `IconCache` 现在固定按 32px 取图标（`GetImage(new SIZE(32,32))`）。需要支持按尺寸取图（48 × DPI 缩放），缓存键加上尺寸。
4. **悬浮球与全屏/游戏。** 球是 Topmost，必须接入 `GameGuard`，否则会盖在游戏画面上。
5. **多显示器 / DPI 变化。** 球的位置必须保存为“比例 + 边”，不能存像素。

## 8. 需要你拍板

1. **悬浮球默认开还是关？** 建议老用户升级后保持关闭，新安装时在新手指南最后一页给一个开关。
2. **热键默认用 `Ctrl+Alt+F`？** 也可以不设默认值，只能从球或托盘打开。
3. **单击磁贴直接打开，还是单击选中、双击打开？** 建议单击直接打开。
4. **名称是否显示扩展名？** 建议跟随资源管理器的「隐藏已知文件类型的扩展名」设置；设置了别名时显示别名。
5. **是否支持把文件拖到球上加入收藏**，以及在面板里拖动磁贴调整顺序？（建议本期只做前者。）
6. **是否记住上次选的类型？** 建议不记，每次都回到「全部」。
7. **类型窗放左侧**（推荐）还是右侧？
