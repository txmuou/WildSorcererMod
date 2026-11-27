# 米源 狂野术士Mod (Miyuan: Wild Sorcerer Mod)

基于 **[BaseLib-StS2](https://github.com/Alchyr/BaseLib-StS2)** 构建的 D&D 风格《杀戮尖塔2》新角色 Mod，将“狂野魔法术士”**米源（Miyuan）**的随机浪涌、法术环位、超魔法与魅惑掌控带入尖塔。

## 角色概览

- **角色名称**：米源（`Miyuan`）— 狂野术士
- **初始生命**：`77`
- **主题色**：奥术紫红（`#b84dff`）
- **初始牌组**：4× `打击`、4× `防御`、1× `混乱箭`、1× `狂野魔法`
- **初始遗物**：`命运之骰`（每回合第一次消耗环位时，触发一次狂野魔法浪涌）
- **本地化支持**：简体中文（`zhs`） / 英文（`eng`）

## 核心机制

- **环位（Spell Slots）**：法术施放资源体系，配合多种回复与减费手段构筑法术连携。
- **狂野魔法浪涌 & 灾难（Wild Magic Surge & Calamity）**：内置 **96 种狂野魔法浪涌（53 正面 / 20 负面 / 9 中立 / 14 整活）** 与 **16 种灾难** 效果；通过「**幸运**」可增加浪涌弹窗中的重掷次数。
- **魅惑（Charm）**：在敌人血条上以粉色进度显示，并在敌人右侧提供独立竖条与悬停提示（支持多人联机分别统计各自魅惑、独立计算减伤与攻击衰减）；累计达到阈值可触发 **动摇**（首击 -3）、**倾心**（首击 -6）乃至 **感化**（魅惑 ≥ 当前生命时直接退场）。
- **魅力（Charisma）**：一次性法术增益，同时强化下一张法术的伤害（多段每段生效）与格挡。
- **超魔法（Metamagic）**：孪生（额外释放）、瞬发（0 能量施放）、远程（单体法术转全体）。
- **专注（Concentration） & 熵变形态**：需要维持环位上限的持续法术，以及包含 **33 种词条** 随机拼接生成的 0 费 0 环位「熵变牌」。

## 当前内容规模

- **85 张专属卡牌**：30 张攻击牌、38 张技能牌、17 张能力牌
- **3 件专属遗物**：`命运之骰`（初始）、`生辰帽`（罕见）、`四叶草`（普通）
- **定制角色美术**：专属战斗立绘、商店站姿与篝火休息坐姿动画

---

## 玩家安装方法

1. **安装前置依赖**：确保已安装 **[BaseLib-StS2](https://github.com/Alchyr/BaseLib-StS2)**（版本 `>= 3.4.8`）。
2. **下载 Mod**：前往本仓库右侧的 **[Releases](../../releases)** 页面，下载最新版本的 `WildSorcererMod-v*.zip`。
3. **解压安装**：将压缩包内的 `WildSorcererMod` 文件夹完整解压至《杀戮尖塔2》游戏目录下的 `mods/` 文件夹中：
   ```text
   Slay the Spire 2/
   └── mods/
       └── WildSorcererMod/
           ├── WildSorcererMod.dll
           ├── WildSorcererMod.pck
           ├── WildSorcererMod.json
           └── 奶龙捧腹大笑.wav
   ```
4. 启动游戏（带 Mod 加载器）即可在选人界面看到 **米源**。

---

## 开发者构建指南

1. **环境要求**：.NET 9.0 SDK、`Slay the Spire 2` 游戏本体（以及 `BaseLib` 依赖）。
2. **配置本机路径**：复制仓库根目录下的 `Directory.Build.props.example`，重命名为 `Directory.Build.props`，并将 `<Sts2Path>` 修改为你本机的《杀戮尖塔2》安装目录。
3. **编译并部署至游戏**：
   ```powershell
   dotnet build
   ```
   编译成功后会自动将 `.dll`、`.pck`、`.json` 等产物复制到游戏 `mods/WildSorcererMod/` 目录。
4. **打包 Release 压缩包**：
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools/pack_release.ps1
   ```
   产物将生成于 `dist/WildSorcererMod-<version>.zip`。
