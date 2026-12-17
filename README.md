# 字幕遮挡（SubtitleBlocker）

看外语片时，把屏幕上中文字幕那一块盖上一层**可调模糊 + 半透明颜色**，能挡住字幕又不像一块生硬的黑块。

单文件 exe，用系统自带的 .NET Framework 编译，免安装。Windows 10 2004 及以上可用。

## 怎么用

不想自己编译的话，直接下载仓库里的 [`dist/SubtitleBlocker.exe`](dist/SubtitleBlocker.exe)。

1. 双击 `SubtitleBlocker.exe`。
2. 屏幕底部会出现一条毛玻璃遮挡条（遮挡框本身没有边框，也看不到提示字），右上角弹出控制面板。
3. **调位置大小**：解锁状态下，按住遮挡条内部拖动可移动；拖四条边或四个角可缩放（鼠标移到边缘会变成缩放光标）。调好后点面板上的「锁定遮挡」，遮挡条会**鼠标穿透**，直接点下面的视频即可，不影响播放器操作。
4. 解锁：按 `Ctrl+N`，或右键右下角托盘图标 →「锁定遮挡」取消勾选。
5. 临时藏起遮挡条：`Ctrl+M`（再按一次恢复显示）。
6. 关闭控制面板会缩到托盘继续工作；右键托盘图标 →「退出」才是真退出。

控制面板能调：

| 控件 | 作用 |
|---|---|
| 模糊程度 | 0–80 px，越大越糊；默认 28 |
| 不透明度 | 颜色覆盖的浓度 0–100%；默认 40% |
| 遮挡颜色 | 黑 / 深灰 / 灰 / 白 / 深蓝 预设，或点「选择颜色…」自选 |
| 锁定遮挡 | 开启后鼠标穿透，不能拖动；快捷键 `Ctrl+N` |
| 显示遮挡 | 关掉即不盖（不退出）；快捷键 `Ctrl+M` |
| 重置位置与大小 | 回到屏幕底部居中的默认条 |
| 恢复默认样式 | 模糊 28 / 不透明度 40% / 黑色 |

设置自动保存在 exe 同目录的 `subtitle-blocker.ini`，下次启动沿用。

## 使用小贴士

- 拖到**字幕所在的那一行**并留一点上下余量，模糊半径大一点（30–40）文字基本认不出来。
- 如果觉得压暗画面太多，把不透明度调到 20–30%、模糊调到 40 左右。
- 白色/浅色遮挡适合深色画面；黑色适合亮画面。
- 遮挡条本身不会出现在截图/录屏里（Windows 显示亲和性），这是正常的。
- 独占全屏的 DirectX 游戏（部分播放器的「独占全屏」）可能会盖在遮挡条之上，这种情况请在播放器里用「无边框全屏/窗口最大化」。
- 控制面板本身是普通置顶窗口，会被录进遮挡区画面，别把它放在遮挡条范围内就行。

## 源码与重新编译

源码在 `src/`，用 Windows 自带的 .NET Framework 编译器构建（无需装 SDK）：

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

编译命令核心：

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /unsafe+ /win32manifest:src\app.manifest /out:dist\SubtitleBlocker.exe src\*.cs /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll
```

### 实现原理（给改代码的自己看）

- `OverlayForm`：无边框、置顶、分层（WS_EX_LAYERED）小窗口。每约 33ms 用 `Graphics.CopyFromScreen` 截取窗口所在屏幕区域，经 `Blurrer`（3 遍盒式模糊 ≈ 高斯）后画到窗口上，再叠一层颜色（不透明度即该颜色 alpha）。
- 防止"自己截到自己"：窗口设了 `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)`，Windows 截屏时跳过它，截到的始终是它下面真实的画面。实测（Win11）：带 WDA 时截取到的是下层内容，不带时截到的是遮挡层自己。
- 鼠标穿透：`WS_EX_LAYERED | WS_EX_TRANSPARENT`，由「锁定遮挡」切换。
- 进程在 manifest 里声明系统级 DPI 感知，坐标全部按物理像素，高分屏下拖动/截取不会错位。
