# Sound Party Companion v0.1.4

适用于 Windows 11 x64 和小米蓝牙音箱 Pro。

- 展开面板新增十段均衡器，提供「低音增强」「人声清晰」预设。使用细圆角滚动条查看全部频段和「应用」按钮。
- 完整安装包自带 Equalizer APO 1.4.2。首次点击「启用均衡器」时，按 Windows 提示授权，组件会自动安装或复用 APO，并绑定小米音箱的立体声输出。缺少 Visual C++ 运行库时会自动联网获取。
- 保留五段测试版已保存的增益和启用状态，新增频段默认 `0 dB`。
- 单个媒体会话读取失败时继续检查其他会话。歌名或歌手读取失败、超时后，选中会话仍保留可用按钮，操作始终发给卡片显示的播放器。

已通过本次实机验收和 205 项自动测试。升级时先从托盘退出正在运行的组件，再运行新版安装包。

- [Windows x64 完整安装包](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.4/SoundPartyCompanion-Setup-0.1.4-win-x64.exe)
- 原夸克网盘链接已失效。需要下载安装时，建议使用 [v0.1.5 正式版](https://github.com/fang-123559/SoundPartyCompanion/releases/tag/v0.1.5)。
- [安装与验收 ZIP](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.4/SoundPartyCompanion-0.1.4-Windows-x64.zip)
- [SHA‑256 校验文件](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.4/SoundPartyCompanion-Setup-0.1.4-win-x64.exe.sha256)
- [打包报告](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.4/packaging-report-0.1.4.json)
- [Equalizer APO 对应源码](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.4/EqualizerAPO-1.4.2-corresponding-source.zip)
- [首次安装与均衡器验收步骤](https://github.com/fang-123559/SoundPartyCompanion/blob/v0.1.4/docs/desktop-eq-acceptance.md)
