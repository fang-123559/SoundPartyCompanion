# Sound Party Companion

非官方、仅本地运行的 Windows 11 x64 桌面音箱伴侣。适用设备：`Xiaomi蓝牙音箱Pro`；设计参考 `MDZ-39-DB / Xiaomi Sound Party`。

**推荐下载 v0.1.5** · [Windows x64 完整安装包](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/SoundPartyCompanion-Setup-0.1.5-win-x64.exe) · [ZIP 分发包](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/SoundPartyCompanion-0.1.5-Windows-x64.zip) · [SHA-256 校验文件](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/SoundPartyCompanion-Setup-0.1.5-win-x64.exe.sha256) · [发布说明](https://github.com/fang-123559/SoundPartyCompanion/releases/tag/v0.1.5)

也可下载 [夸克网盘 ZIP 镜像](https://pan.quark.cn/s/7cfcb3ac2c40?pwd=xcjw)（提取码 `xcjw`）。

### 产品演示

36 秒横屏宣传片《听见留白》展示小米蓝牙音箱 Pro 在 Windows 桌面上的电量、音量调节、媒体播放和连接状态。

[![Sound Party Companion 展开组件、调音量和暂停播放的片段预览](https://raw.githubusercontent.com/fang-123559/SoundPartyCompanion/2f6f9537f9f23a3912921f178c177c8ce9c6d99a/SoundPartyCompanion-v0.1.3-README-preview.webp)](https://github.com/fang-123559/SoundPartyCompanion/raw/2f6f9537f9f23a3912921f178c177c8ce9c6d99a/SoundPartyCompanion-v0.1.3-Promo-16x9.mp4)

[下载完整 36 秒横屏宣传片（1080p MP4）](https://github.com/fang-123559/SoundPartyCompanion/raw/2f6f9537f9f23a3912921f178c177c8ce9c6d99a/SoundPartyCompanion-v0.1.3-Promo-16x9.mp4)

### 实机界面

| 紧凑卡片 · 等待音频连接 | 展开面板 · 音量就绪 |
| --- | --- |
| <img src="docs/screenshots/widget-compact.png" width="300" alt="小米音箱重连时的紧凑卡片，音量显示为两条短横线"> | <img src="docs/screenshots/widget-expanded.png" width="330" alt="展开面板显示 A2DP 立体声输出，当前音量为 12%"> |

`v0.1.5` 修复均衡器首次启用时无法识别英文设备名 `Xiaomi Sound Party` 的问题。设置失败时，面板会显示具体原因或安装程序退出代码。

十段均衡器带「低音增强」「人声清晰」预设和适配深色面板的细圆角滚动条。读取播放状态出错时，组件继续检查其他会话。歌名或歌手读取超时后，仍保留选中会话的可用媒体按钮。

安装包自带 .NET 10 运行库和 Equalizer APO 1.4.2。升级时会保留五段测试版已有的 EQ 增益和启用状态，新增频段从 `0 dB` 开始。

## 安装与首次使用

如果不熟悉 GitHub，可以请 AI 助手帮你下载 Windows 安装包并指导安装。

- **AI 对话**可复制[下载提示词](https://github.com/fang-123559/Sound-Party-Companion-AI-Agent-download/blob/main/download-with-ai.txt)，请助手给出 Windows 版的下载和安装步骤。
- **Agent Skill**可通过[导入说明](https://github.com/fang-123559/Sound-Party-Companion-AI-Agent-download)下载。有本机权限的 Agent 可代下载并核对 SHA‑256。

豆包对话和豆包工作是已实测的示例，可查看[导入说明及实测反馈](https://github.com/fang-123559/Sound-Party-Companion-AI-Agent-download#豆包工作)。

下载 ZIP 后请先完整解压。ZIP 包含完整安装包、《更新与使用说明》和 Equalizer APO 对应源码。覆盖安装前从托盘退出旧版，原有设置会保留。

1. 在 Windows“设置 → 蓝牙和设备”配对音箱，并保持蓝牙开启。
2. 从上方选择完整安装包或 ZIP，用 GitHub 发布页提供的同版 SHA-256 文件核对安装包。源码提交及构建环境见 [v0.1.5 打包报告](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/packaging-report-0.1.5.json)。
3. 运行安装包。默认安装到当前用户的 `%LocalAppData%\Programs\SoundPartyCompanion`，无需管理员权限，也无需另装 .NET。
4. 从开始菜单打开 Sound Party Companion。组件区分“已配对但离线”“已连接”和“当前输出”；点击卡片展开音量、静音和可用媒体控制。
5. 托盘菜单可显示/隐藏、打开设置、导出诊断和退出。首次使用默认启用登录启动，可在设置关闭；`Alt+F4` 隐藏到托盘。
6. 打开设置时，设置面板在原位置替换组件；关闭后恢复组件的位置和紧凑/展开状态。透明度调整在返回组件后查看；“组件位置”行可重置组件位置。

### 首次启用十段均衡器

1. 连接小米音箱，将它设为当前立体声输出。展开组件，打开「均衡器」，点击「启用均衡器」。
2. 需要设置时，在 Windows 授权提示中点一次「是」。组件使用安装包内的 Equalizer APO 自动安装或复用引擎，并绑定音箱。缺少 Visual C++ 运行库时会自动联网获取。
3. 显示「已启用 · 仅此音箱」后，调整频段或选择预设，再点「应用」。设置作用于当前 Windows 电脑发往音箱的立体声输出。
4. 如果启用失败，请截图保留均衡器面板的完整提示和退出代码，并一并反馈 Windows 当前输出设备的名称。

安装包未签名，Windows 可能显示 SmartScreen 提示。SHA256 校验内容完整性，不代表发布者身份认证。

升级保留设置、设备选择缓存及低电提醒去重状态。卸载默认保留数据；明确选择删除才清理固定配置和四份应用日志。未知文件、链接与已导出诊断 ZIP 保留。

### 双击安装包没有反应

1. 核对安装包的 SHA-256 与项目发布页提供的同版本校验文件一致。
2. 右键安装包，打开 **属性 → 常规**。若底部「安全」提示右侧有 **解除锁定**，勾选后点 **应用 → 确定**，再双击安装包。这一步只移除该文件的下载标记。
3. 如果没有这个选项，或重试后仍未弹出安装向导，请查看 **Windows 安全中心 → 病毒和威胁防护 → 保护历史记录**。反馈时附上 Windows 版本和出现的提示。

## 功能与限制

- 蓝牙真实连接状态、A2DP 当前输出切换、音量、静音、Windows 媒体播放控制。
- Windows HFP 系统电量、采集时间与缓存过期提示；20%/10% 低电提醒可关闭，同一放电区间去重。
- 紧凑、展开、离线组件；多屏位置记忆、DPI 适配、置顶与透明度设置。
- 十段 EQ、低音增强和人声清晰预设，支持在面板内滚动查看全部频段。
- 媒体按钮依赖播放器提供的 Windows 能力；没有媒体会话时隐藏媒体区。
- 不提供充电识别，不根据电量上升或 USB 插拔推断充电。USB-C 只作为供电路径，蓝牙断开仍显示离线。
- 音箱机身的 Bass Boost、灯效与 HFP 切换入口保持隐藏；不支持 TWS、Party Connect、多音箱、其他型号兼容承诺、OTA、自动更新或代码签名。

### Windows 音频与设备接口

```mermaid
flowchart LR
    A["Windows 蓝牙"] --> B["连接状态"]
    C["Windows Core Audio"] --> D["A2DP 输出、音量与静音"]
    E["Windows 媒体会话"] --> F["播放信息与可用媒体控制"]
    G["Windows HFP 设备属性"] --> H["电量与低电提醒"]
    I["Equalizer APO"] --> J["音箱立体声输出的十段均衡器"]
```

## 诊断与反馈

右键托盘 →“导出诊断”→ 选择本地 ZIP 保存位置。取消不生成文件，不覆盖已有文件，也不会自动上传。

诊断包仅包含版本、基础状态和脱敏固定日志；不含配置、设备选择缓存、设备标识、用户名、个人路径或媒体信息。反馈时说明 Windows 版本、应用版本、复现步骤及期望/实际行为，检查 ZIP 后再主动分享。

## 本地构建

```powershell
.\scripts\install-dotnet.ps1
.\scripts\package.ps1
```

打包脚本会依次还原、构建、测试、发布并编译安装器。只验证工程时可运行 `.\build.ps1 -Task All`。

固定 SDK `10.0.402`，C# 12，Windows 目标后缀保持 `windows10.0.19041.0`，实际产品系统要求 Windows 11 x64。SDK 下载按微软官方发布元数据校验 SHA512；构建工具在 `.tools/`，NuGet 包在 `.packages/`。

安装器使用项目内便携 Inno Setup `7.1.0`，校验官方 `Pyrsys B.V.` 签名；当前编译器标示 `Non-commercial use only`。本项目为个人、非商业项目，许可声明见 [第三方声明](./THIRD-PARTY-NOTICES.md)。

本地产物位于 `artifacts/installer/`，含安装包、SHA‑256、打包报告和 APO 对应源码归档。报告记录 SDK、运行时、源码提交、工作树状态及载荷哈希。Windows 构建会执行测试、发布和安装器编译。[GitHub Actions](https://github.com/fang-123559/SoundPartyCompanion/actions/workflows/build.yml)

## 文档与许可

- [更新日志](./CHANGELOG.md) · [v0.1.5 发布说明](./docs/release-0.1.5.md) · [v0.1.4 十段均衡器验收](./docs/desktop-eq-acceptance.md)
- [产品说明](./PRD.md) · [技术规格](./SPEC.md)
- [界面与交互](./DESIGN.md) · [版本与功能范围](./PLAN.md)
- [MIT LICENSE](./LICENSE) · [第三方声明](./THIRD-PARTY-NOTICES.md)
- [历史版 v0.1.3 的 GitHub 发行页](https://github.com/fang-123559/SoundPartyCompanion/releases/tag/v0.1.3) · [历史版 v0.1.3 夸克网盘 ZIP](https://pan.quark.cn/s/b9c13da5d6ff)

不使用小米账号、云服务或遥测；所有设置和日志留在本机。本项目不隶属于或代表小米官方。
