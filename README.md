# Blue Archive Viki（BAViki）· 蔚蓝档案四语术语对照 + 资料库

C# / .NET 10 + WinForms 写的离线术语工具：把《蔚蓝档案（Blue Archive）》的游戏内容做成 **中文 / English / 日本語 / 한국어** 四语对照表，按「大块 → 小块」两级分类索引，可检索、可只看官方译名，能导出 CSV / Markdown / JSON。

- 规模：**9 个大块 / 47 个小块 / 402 条术语**，其中角色 166 条（对齐全角色名册）
- 中文列以**国服（简中）官方译名**为主，第二列收**日服写法 / 国际服繁中 / 民间 / 黑话**的差异
- 每条带 `source`（官方 / 官方·简中 / 官方·国际服 / 社区），界面可勾选「只看官方译名」
- 角色条目额外带 **全名（四语）+ 星级 + 限定 + Spine 内部文件名 + 皮肤数**
- 纯离线、纯 JSON 数据，加词条不用改代码

> **下载**：[BAViki-Setup-1.0.0.msi](https://github.com/xiaolizi2000/Blue-Archive-Viki-BAViki/releases/download/v1.0.0/BAViki-Setup-1.0.0.msi) ｜ [全部发行版](https://github.com/xiaolizi2000/Blue-Archive-Viki-BAViki/releases)

![主界面](export/ui-main.png)

## 一、分类索引（9 大块 · 47 小块）

| # | 大块 | English | 条数 | 小块 |
|---|------|---------|------|------|
| 01 | 世界观与世界 | World & Setting | 36 | 核心设定 13、地理与场所 11、势力与组织 6、概念与名词 6 |
| 02 | 学园 | Academies | 22 | 三大校 3、主要学园 11、分派与特别班 8 |
| 03 | 社团与组织 | Clubs & Organizations | 42 | 阿拜多斯 1、格黑娜 7、三一 8、千年 7、百鬼夜行 5、山海经 5、红冬 3、阿里乌斯 2、瓦尔基里/SRT 4 |
| 04 | 角色 | Characters | 166 | 阿拜多斯 7、格黑娜 24、三一 29、千年 25、百鬼夜行 18、山海经 8、红冬 13、阿里乌斯 5、瓦尔基里/SRT 11、联邦学生会/夏莱 8、狂猎 9、奥德赛 2、海兰德铁道 3、联动作品 4 |
| 05 | 战斗系统 | Combat | 59 | 部队与职能 7、地形与装甲 12、技能与状态 9、玩法模式 13、首领 18 |
| 06 | 养成与道具 | Items & Progression | 27 | 货币 10、培养素材 6、装备与专属武器 4、商店与制造 7 |
| 07 | 界面与功能 | UI & Features | 17 | 主界面 6、招募与卡池 4、社交 3、其他功能 4 |
| 08 | 剧情与活动 | Story & Events | 12 | 主线篇章 7、活动与支线 5 |
| 09 | 术语与黑话 | Slang & Abbreviations | 21 | 中文社区黑话 13、缩写与简称 8 |

分类按「玩家查词的场景」切：校名怎么念查 02，某个学生四语怎么写查 04，看不懂攻略里的「总力战 / 大决战」查 05，看不懂群里黑话查 09。

## 二、怎么用

**图形界面**

```
src\BAViki.App\bin\Debug\net10.0-windows\BAViki.exe
```

- 左侧树：`全部词条` → 9 个大块 → 47 个小块，节点右侧是该类条数
- 右侧列表：中文 / 其他中文译名 / English / 日本語 / 한국어 / 备注，搜索关键词黄底高亮
- 右下详情：四语、全名、备注、来源，角色还显示星级与 Spine 文件名，可一键「复制四语」
- 搜索：任意语言都能搜，空格分词 AND（`白子 Shiroko` 也行）
- 快捷键：`Ctrl+F` 查找、`F5` 重新加载数据、`Esc` 清空搜索、双击某行复制该行 TSV

![角色详情](export/ui-character.png)

**命令行**

```
BAViki.exe --check                           体检 + 打印分类统计
BAViki.exe --export <目录>                   导出 CSV / Markdown / JSON（默认 export\）
BAViki.exe --import-students <原始数据目录>   用 students.json 重建角色块
BAViki.exe --shot <png> [词条id]             把界面渲染成图片（写文档用）
BAViki.exe --help                            帮助
```

**编译**

```
dotnet build BAViki.slnx
```

> 解决方案是 `BAViki.slnx`（.NET 新格式），不是 `.sln`，`dotnet sln` 相关命令要写 `.slnx`。
> 本机环境变量 `Version=V7.26.22` 会被 MSBuild 当成项目版本号导致 restore 报 NU1105，所以两个 csproj 都写死了 `<Version>1.0.0</Version>`；碰到莫名报错先 `Remove-Item Env:Version`。
> 用 PowerShell 验证 GUI / `--shot` 时必须 `Start-Process -Wait`，否则该次调用结束进程就被回收，截图来不及生成。
> 列表是自绘 ListView：行底色要写在 `DrawSubItem` 里逐格填，**不能在 `DrawItem` 里整行填色**——否则鼠标悬停、滚动这类局部重绘时会把已画好的子列盖掉，只剩第一列文字。

**安装包（MSI）**

用 WiX Toolset v3.14 打一个安装包，一条命令搞定：

```
pwsh setup\build-setup.ps1              # 默认 1.0.0，产物 dist\BAViki-Setup-1.0.0.msi
pwsh setup\build-setup.ps1 -Version 1.0.1
```

脚本会自动 `dotnet publish` → 按发布目录生成 `setup\Package.wxs`（文件列表、目录树都自动列）→ `candle` → `light`。

安装包行为：

| 项 | 值 |
|---|---|
| 安装位置 | `%LOCALAPPDATA%\Programs\BAViki`（当前用户，不弹 UAC） |
| 界面 | WiX 标准 UI（中文）：许可协议 → 选择安装目录 → 进度 → 完成 |
| 快捷方式 | 开始菜单 `BAViki\Blue Archive Viki` + 桌面 `Blue Archive Viki` |
| 卸载 | 设置 → 应用 → 「Blue Archive Viki (BAViki)」，目录与快捷方式一并清掉 |
| 升级 | 同一 UpgradeCode，装新版本会自动替换旧版本（降级会被拦） |
| 静默安装 | `msiexec /i BAViki-Setup-1.0.0.msi /qn` |

MSI 约 0.9 MB（cab 压缩了 2.6 MB 的 `wiki.json`）。装完的目录结构就是 `BAViki.exe` + `data\` 9 个 JSON + `data-wiki\wiki.json`，与发布目录一致。

## 三、译名取舍

| 情况 | 处理 |
|------|------|
| 角色名 | 中文列用 kivo 名册的官方简中**全名**（砂狼白子、小鸟游星野、空崎日奈、陆八魔阿露），原通称收进第二列标注「（简称）」 |
| 国际服译名不同 | 第二列追加「（国际服）」；只是简繁字形差异（小鳥遊星野）或混了英文（砂狼白子＊TERROR）的不单列 |
| 有国服官方译名 | 中文列用国服（歌赫娜学院、崔尼蒂综合学院、千禧年科技学院、阿拜多斯高等学院、山海经高等学院、瓦尔基丽警员学院、海兰德铁道学院、克罗诺斯学院…） |
| 国服与日服/国际服不同 | 中文列国服，其余进第二列（三一综合学园、红冬联邦学园、阿里乌斯分校、千禧年自治区…；国际服繁中如 弥香/未花、都子/宫子、阳奈/日奈、乃爱/诺亚、彩奈/阿洛娜） |
| 分类小块名 | 与正表统一用国服简称：歌赫娜 / 崔尼蒂 / 千禧年 / 百鬼夜行联合 / 红冬联邦 / 瓦尔基丽 / SRT（旧写法只出现在备注里） |
| 只有民间叫法 | 中文列用通行译名，`source` 标「社区」，别名进第二列 |
| 首领（Boss）名 | 无统一官方译名，统一 `source=社区`，备注给罗马音 |
| 系统术语 | 优先国服（总力战、大决战、制约解除决战、战术对抗战、合同火力演习、综合战术测试、悬赏通缉、特别委托、青辉石、信用点、战术教育BD、技术笔记、秘传笔记、神名碎片…） |

数据来源：

- **角色名册**：kivo.wiki（基沃托斯古书馆）学生数据，经 [BA-characters-internal-id](https://github.com/Agent-0808/BA-characters-internal-id) 的 `students.json` / `schools.json` 获取（数据 CC BY-SA 4.0），提供中/繁/日/韩/英五套姓名、星级、限定、Spine 文件名、皮肤数
- **校名与系统术语**：Nexon Games 官方多语站点、国服官方 help 资料
- **译名差异**：萌娘百科《蔚蓝档案/译名对照表》（日服原文 / 共识译名 / 国际服 / 简中服 / 民间 / 英文名 六列）、日服攻略 wiki 用语集

译名随各服更新会变，`source` 与「其他中文译名」列就是留给这种不确定性的。

## 四、BAViki 资料库（非官方 Wiki）

主界面「文件 → 打开 BAViki 资料库…」（F2）另开一个资料库窗口：左分类、中条目、右档案卡，可搜索整库。名字里的「Viki」是刻意与官方/社区 Wiki 区分：这套数据由本工具自行整理，并非任何官方 Wiki。条目列表按分类字段自动分组：角色档案按**学校**（崔尼蒂 36、歌赫娜 34、百鬼夜行 30…）、道具与家具按**类型**（家具 1107…）、音乐按**专辑**（游戏内曲目 418…），组内条目按名册顺序排列，组头带条数；分组头已经写了学校/类型，摘要列就只显示社团或星级，不再重复。全库搜索时不分组，跨分类平铺结果。条目列表的「名称」列直接显示 **中文名　日文名  英文名**（如「小鸟游星野　小鸟游 ホシノ  Takahashi Hoshino」），名称过长的条目悬停有完整提示。

| 分类 | 条数 | 内容 |
|------|------|------|
| 角色档案 | 371 | 中文/日文/英文/韩文/繁中名、学校、社团、年级、年龄、身高、生日、兴趣、日服与国服声优、设计/插画、星级与限定、武器、定位、编成、攻击/防御属性、地形适性、三服实装日期、皮肤、礼物偏好、Spine 文件、kivo ID、简介全文、立绘头像 |
| 学园与组织 | 30 | 日文原名、简中官方名、简介 |
| 装备 | 81 | 简中名、日文名、图标 |
| 道具与家具 | 2043 | 类型、稀有度、说明 |
| 音乐 | 1048 | 曲名、作曲、专辑、用途、原始文件名 |
| 数据源清单 | 8 | 按格式分类的资源目录（见下表） |

数据由 `data-raw\sources` 下的原始文件生成为 `data-wiki\wiki.json`：

```
BAViki.exe --build-viki data-raw\sources data-wiki\wiki.json
BAViki.exe --shot-viki export\wiki-students.png students s76
```

### 按格式分类的数据源

| 格式 | 资源 | 本地缓存 | 用途 |
|------|------|----------|------|
| JSON | BA-characters-internal-id `students.json` | 354 人 | 角色全名、学校、星级、Spine、皮肤 |
| JSON | StuArchive（Kivo Wiki 静态镜像） | 521 条列表 + 529 份档案 + 学园/装备/道具/音乐 | 角色档案主体、学园、装备、道具、音乐 |
| JSON | Kivo Wiki API `/api/v1/data/students` | 53 页 | 在线刷新学生名册与头像 |
| REST API | blue-archive-api（skyia）`/api/students` | 单页 100 条 | 武器、定位、攻击/防御属性、地形适性 |
| CSV | BA-characters-internal-id `students_data.csv` | 788 行 | Spine 文件编号、学校官方名、四语扁平表 |
| 词库 / 纯文本 | BlueArchive_NameMatrix `BA_NameMatrix.dat` | 未内置 | 输入法快捷输入学生名 |
| 客户端原始数据 | arisu-archive/bluearchive-data | 未内置 | 战斗数值、关卡、装备原始表 |
| 语音资源索引 | BlueArchiveVoice / voice-downloader | 未内置 | 按角色与皮肤定位语音文件 |

许可：kivo / StuArchive 数据为 CC BY-NC-SA 4.0（保留 Kivo、Nexon、Yostar 原始声明）；BA-characters-internal-id 为 CC BY-SA 4.0。

### 踩坑记录（BAViki 资料库部分）

> 371 而不是 529：kivo 每个皮肤都是独立页面，导入时按「中文名+日文名」合并，皮肤收进同一张卡片的「皮肤」行。
> 截图里头像空白：`async void` 加载头像时，`SaveShot` 同步阻塞了消息循环，续体跑不到。改成在 `SaveShot` 里先同步补图（`Task.Run` 包一层避免 UI 线程死锁），并且头像用 Panel 的 `Paint` 直接画，不用 `PictureBox`（`DrawToBitmap` 打印不出 PictureBox 里的图）。

## 五、数据格式

`data\01-world.json … 09-slang.json`，一个大块一个文件：

```json
{
  "order": 4,
  "id": "character",
  "zh": "角色",
  "en": "Characters",
  "desc": "大块说明",
  "subs": [ { "id": "char-abydos", "zh": "阿拜多斯", "en": "Abydos" } ],
  "entries": [
    {
      "id": "h-ab-01",
      "sub": "char-abydos",
      "zh": "白子",
      "zhAlt": "砂狼白子",
      "en": "Shiroko",
      "ja": "シロコ",
      "ko": "시로코",
      "note": "阿拜多斯二年级，对策委员会；爱骑车，行动力极强",
      "source": "官方",
      "fullZh": "砂狼白子",
      "fullJa": "砂狼シロコ",
      "fullKo": "스나오오카미시로코",
      "fullEn": "Sunaookami Shiroko",
      "meta": "★3 · Spine CH0188 · 皮肤 2"
    }
  ]
}
```

- `sub` 必须指向本块 `subs` 的 id，`id` 全局唯一，四个语种不能为空——否则 `--check` 会报出来
- `fullZh / fullJa / fullKo / fullEn`：姓+名的全名（角色专用，非角色留空，界面会自动收起这一行）
- `meta`：结构化资料串（星级、限定、Spine 内部文件名、皮肤数）
- 新增一个大块：加一个 `10-xxx.json` 即可，界面与导出自动带上（按 `order` 排序）
- **同一目录下不要放备份 json（如 `04-character.backup.json`）**，加载器会把它也读进来，造成 id 重复

## 六、刷新角色数据

```
# 1. 从 kivo 镜像取原始数据（也可手动下载覆盖）
#    https://agent-0808.github.io/BA-characters-internal-id/data/students.json
#    https://agent-0808.github.io/BA-characters-internal-id/data/schools.json

# 2. 重建角色块
BAViki.exe --import-students data-raw data\04-character.json

# 3. 复核 + 重新导出
BAViki.exe --check
BAViki.exe --export export
```

导入器会：按日文名把官方名册和你手写的词条对上（对上的保留你写的中文差异与备注，只补全名/星级/Spine），对不上的按学园新建；学园与小块 id 的映射写在 `StudentImporter.SchoolSub`，新增学园时加一行即可。

## 七、工程结构

```
BAViki.slnx
├─ data\                     9 个分类 JSON（词条数据，可直接改）
├─ data-raw\                 kivo 原始 students.json / schools.json 与旧版备份
├─ export\                   CSV / Markdown / JSON 导出、界面截图
├─ setup\                    安装包：build-setup.ps1 / Package.wxs / License.rtf
├─ dist\                     打包临时目录：publish\ 与 BAViki-Setup-*.msi（不入库）
└─ src\
   ├─ BAViki.Core\          与界面无关的核心库
   │   ├─ Models.cs          CategoryBlock / SubCategory / TermEntry
   │   ├─ TermDatabase.cs    加载 JSON、校验、统计
   │   ├─ TermSearch.cs      四语分词检索
   │   ├─ ExportService.cs   CSV / Markdown / JSON 导出
   │   └─ StudentImporter.cs kivo 名册 → 角色块重建
   └─ BAViki.App\           WinForms 界面 + 命令行
       ├─ MainForm.cs        主窗口：树、列表、详情、搜索
       ├─ TermDetailPanel.cs 详情卡片（含全名行）
       ├─ Ui.cs / Theme.cs   自绘控件与配色
       └─ Program.cs         入口 / CLI / --shot
```

核心库不引用 WinForms，想换 WPF、Avalonia 或做成网页，数据层、检索与导出可以直接复用。
