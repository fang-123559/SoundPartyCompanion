# Sound Party Companion v0.1.5

适用于 Windows 11 x64 和小米蓝牙音箱 Pro。

- 修复首次启用均衡器时无法识别英文设备名 `Xiaomi Sound Party` 的问题，已通过实机复测。
- 均衡器设置失败时显示具体原因。遇到未知错误时会显示安装程序退出代码。

## 下载

- [GitHub Windows x64 完整安装包（推荐）](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/SoundPartyCompanion-Setup-0.1.5-win-x64.exe)
- [GitHub Windows x64 ZIP，含使用说明](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/SoundPartyCompanion-0.1.5-Windows-x64.zip)
- [夸克网盘 ZIP 镜像](https://pan.quark.cn/s/7cfcb3ac2c40?pwd=xcjw)（提取码 `xcjw`）
- [安装包 SHA-256](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/SoundPartyCompanion-Setup-0.1.5-win-x64.exe.sha256) · [打包报告](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/packaging-report-0.1.5.json) · [Equalizer APO 对应源码](https://github.com/fang-123559/SoundPartyCompanion/releases/download/v0.1.5/EqualizerAPO-1.4.2-corresponding-source.zip)

## 安装与使用

1. 在 Windows 蓝牙设置中连接音箱。已安装旧版时，从托盘退出组件。下载 ZIP 后请先完整解压，再运行 `SoundPartyCompanion-Setup-0.1.5-win-x64.exe`。覆盖安装会保留原有设置。
2. 从开始菜单打开 Sound Party Companion，点击桌面上的音箱卡片可以调音量。使用均衡器时，在 Windows 声音设置中将当前输出切到小米音箱的立体声设备。
3. 展开组件的「均衡器」，点「启用均衡器」。需要授权时在 Windows 提示中点「是」。安装包已包含 Equalizer APO，组件会自动安装或复用，并绑定音箱。缺少 Microsoft Visual C++ 运行库时会联网获取。
4. 显示「已启用 · 仅此音箱」后，选择「低音增强」「人声清晰」或手动调节十个频段，再点「应用」。设置作用于这台 Windows 电脑发往音箱的立体声输出。

启用失败时，请反馈 Windows 当前输出设备的名称和均衡器面板的完整提示，包含可能显示的退出代码。
