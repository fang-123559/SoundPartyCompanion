# Equalizer APO 源码包

Equalizer APO 1.4.2 由 Jonas Thedering 及贡献者开发。本安装包使用 [官方 1.4.2 发行版](https://sourceforge.net/projects/equalizerapo/files/1.4.2/) 中未经修改的 Windows x64 Equalizer APO、FFTW 和 libsndfile 二进制文件。本源码包附带这些项目的源码归档和许可文本。Equalizer APO 源码归档保留上游源码及构建文件，移除了原归档内预编译的 DLL 和工具二进制文件。

`Setup.iss` 依据 Equalizer APO 的 `DeviceAPOInfo.cpp` 实现针对单个小米音箱立体声端点的绑定。本源码包附带 GPL 许可的安装脚本、构建脚本及默认配置。将集成文件放入 Sound Party Companion 检出的 `installer/equalizer-apo/` 后，运行 `scripts/package.ps1` 构建安装包及源码归档。

Windows 版 libsndfile 1.2.2 使用 [上游发布流程](https://github.com/libsndfile/libsndfile/blob/1.2.2/.github/workflows/action.yml) 的 `x64-windows-static` 配置。编解码库的版本和构建补丁可在对应的 [vcpkg 端口快照](https://github.com/microsoft/vcpkg/tree/0fa8459cf3a7caca7adc58f992bc32ff13630684/ports) 查阅。源码包附带 Ogg、mpg123、FLAC、Vorbis、Opus 和 LAME 的源码，许可文本汇集在 `libsndfile-COPYING.txt`。Ogg 使用 [Xiph.Org 发布的 1.3.5 源码包](https://github.com/xiph/ogg/releases/tag/v1.3.5)。
