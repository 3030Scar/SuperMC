# Windows 任务栏图标问题报告

## 📋 问题摘要

**项目**: Emerald (Minecraft Launcher)
**框架**: .NET 9 + Uno Platform / .NET 8 + WinUI 3
**问题**: Windows 任务栏和 Alt+Tab 多任务预览显示默认白色图标，而不是自定义的应用图标
**状态**: ❌ 未解决（已尝试所有常规方法）

---

## 🎯 预期行为 vs 实际行为

### 预期

- 任务栏显示自定义的绿色/蓝色应用图标
- Alt+Tab 多任务切换器显示自定义图标
- 窗口左上角显示自定义图标

### 实际

- ✅ 窗口标题栏左上角：**显示正确**（自定义图标）
- ❌ 任务栏：**显示白色默认图标**
- ❌ Alt+Tab 多任务预览：**显示白色默认图标**
- ❌ 文件资源管理器中的 .exe 文件：**显示白色默认图标**🖥️ 环境信息

### 系统环境

- **操作系统**: Windows 11 (推测，基于日志中的 `windows10.0.26100`)
- **Windows SDK**: 10.0.26100
- **.NET 版本**:
  - .NET 9.0.12 (Emerald 项目)
  - .NET 8 (Emerald.App 项目)
- **Visual Studio**: 2022 (路径: `D:\ProgressFiles\VisualStudio2022`)

### 项目信息

```
项目结构:
- Emerald (主项目, .NET 9, Uno Platform)
  - 目标: net9.0-windows10.0.26100
  - 输出: D:\DockFiles\programme\VS2022\SuperMC-2\Emerald\bin\Debug\net9.0-windows10.0.26100\
  
- Emerald.App (备用项目, .NET 8, WinUI 3)
  - 目标: net8.0-windows10.0.26100
```

### 图标文件信息

```
源文件: Emerald\Assets\Icon.ico
大小: 12,754 bytes
格式: .ico (包含多个尺寸)
路径: D:\DockFiles\programme\VS2022\SuperMC-2\Emerald\Assets\Icon.ico
```

---

## ✅ 已验证的成功部分

### 1. 图标文件存在且正确

```powershell
# 验证命令输出
PS> Get-Item "D:\DockFiles\programme\VS2022\SuperMC-2\Emerald\Assets\Icon.ico"

Mode    LastWriteTime         Length Name
----    -------------         ------ ----
-a----  [Date]                 12754 Icon.ico
```

### 2. 图标已嵌入到 EXE 文件

```powershell
# 验证命令输出
PS> .\CheckIconInExe.ps1
=== Icon Verification ===
EXE found: D:\DockFiles\programme\VS2022\SuperMC-2\Emerald\bin\Debug\net9.0-windows10.0.26100\Emerald.exe
Size: 415 KB

Testing icon extraction...
OK: Icon extracted successfully!
   Dimensions: 32x32
   Handle: 31656461
```

✅ **确认**: 图标已成功嵌入到 .exe 文件的资源段中。

### 3. AppWindow.SetIcon() 成功执行

```csharp
// 调试输出
✓ Window icon set successfully: D:\DockFiles\programme\VS2022\SuperMC-2\Emerald\bin\Debug\net9.0-windows10.0.26100\Assets\Icon.ico
   Icon file size: 12754 bytes
```

✅ **确认**: 运行时图标设置 API 成功执行。

### 4. 窗口图标显示正确

- 窗口左上角的小图标：✅ **显示自定义图标**
- 这证明 `AppWindow.SetIcon()` 对窗口图标有效

---

## ❌ 已尝试的解决方法（全部无效）

### 方法 1: 清除 Windows 图标缓存

**尝试次数**: 5+ 次
**步骤**:

```powershell
# 停止 Explorer
Stop-Process -Name explorer -Force

# 删除缓存文件
Remove-Item "$env:LOCALAPPDATA\IconCache.db" -Force
Remove-Item "$env:LOCALAPPDATA\Microsoft\Windows\Explorer\iconcache*.db" -Force -Recurse
Remove-Item "$env:LOCALAPPDATA\Microsoft\Windows\Explorer\thumbcache*.db" -Force -Recurse

# 清除系统缓存
ie4uinit.exe -show

# 重启 Explorer
Start-Process explorer.exe
```

**结果**: ❌ 任务栏图标仍然是白色

---

### 方法 2: 重启电脑

**尝试次数**: 2+ 次
**步骤**: 完全重启 Windows
**结果**: ❌ 任务栏图标仍然是白色

---

### 方法 3: 配置 ApplicationIcon 属性

**文件**: `Emerald\Emerald.csproj`
**代码**:

```xml
<PropertyGroup>
  <ApplicationIcon>Assets\Icon.ico</ApplicationIcon>
</PropertyGroup>
```

**结果**: ✅ 图标嵌入成功，但 ❌ 任务栏仍显示白色图标

---

### 方法 4: 使用 AppWindow.SetIcon() API

**文件**: `Emerald\Helpers\WindowManager.cs`
**代码**:

```csharp
public static void SetWindowIcon(this Window window, string iconpath = "icon.ico")
{
    try
    {
        var hWnd = WindowNative.GetWindowHandle(window);
        var windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
        var appWindow = AppWindow.GetFromWindowId(windowId);
      
        var absolutePath = Path.GetFullPath(iconpath);
        appWindow.SetIcon(absolutePath);
    }
    catch (Exception ex) { /* 已记录 */ }
}
```

**调用位置**: `Emerald\App.xaml.cs` 第 113 行

```csharp
MainWindow.SetWindowIcon("Assets/Icon.ico");
```

**结果**: ✅ 窗口图标更新，但 ❌ 任务栏图标不变

---

### 方法 5: 复制图标文件到输出目录

**已确认存在的文件**:

```
✓ Emerald\bin\Debug\net9.0-windows10.0.26100\icon.ico (12,754 bytes)
✓ Emerald\bin\Debug\net9.0-windows10.0.26100\Assets\Icon.ico (12,754 bytes)
✓ Emerald\bin\Debug\net9.0-windows10.0.26100\Assets\icon.ico (12,754 bytes)
```

**结果**: ❌ 无效

---

### 方法 6: 更改应用程序标题

**尝试**: 将窗口标题从 "Emerald" 改为 "Emerald Launcher"
**目的**: 让 Windows 认为这是一个新应用，绕过缓存
**结果**: ❌ 无效

---

### 方法 7: 删除 EXE 后重新构建

**步骤**:

```powershell
Remove-Item "Emerald\bin\Debug\net9.0-windows10.0.26100\Emerald.exe" -Force
dotnet clean "Emerald\Emerald.csproj"
dotnet build "Emerald\Emerald.csproj" --configuration Debug --no-incremental
```

**结果**: ❌ 无效

---

### 方法 8: 尝试使用 Win32 资源文件 (.rc)

**尝试**: 创建 `Emerald.rc` 文件并编译为 `.res`
**结果**: ❌ 与 ApplicationIcon 冲突，构建报错：

```
指定了冲突的选项: Win32 资源文件；Win32 图标
```

---

## 🔍 诊断信息

### 1. 应用类型检测

```
App is UNPACKAGED (Win32)
Taskbar icon comes from embedded .ico resource
```

✅ **确认**: Emerald 是 Win32 应用（非 MSIX 打包），任务栏图标应该来自嵌入的 .ico 资源。

### 2. Package.appxmanifest 分析

```xml
<Application Id="App" Executable="$targetnametoken$.exe" EntryPoint="$targetentrypoint$">
  <uap:VisualElements DisplayName="SuperMC" 
                      Square150x150Logo="Assets\MediumTile.png" 
                      Square44x44Logo="Assets\AppIcon.png">
  </uap:VisualElements>
</Application>
```

**问题**: `Square44x44Logo` 指向 `Assets\AppIcon.png`，但该文件实际不存在（已被移除）。

**尝试修复**: 未尝试（因为应用是 UNPACKAGED，不应该使用 appxmanifest 的图标）

### 3. 调试日志片段

```
✓ Window icon set successfully: D:\...\Emerald\bin\Debug\net9.0-windows10.0.26100\Assets\Icon.ico
   Icon file size: 12754 bytes

01-22 03:32:26.215 I/Emerald.CoreX.Notifications.NotificationService: Created info notification...
01-22 03:32:26.239 E/Emerald.CoreX.Notifications.NotificationService: Created error notification...
```

✅ **确认**: 应用正常运行，图标设置代码执行成功。

---

## 🤔 可能的原因分析

### 理论 1: Uno Platform 的特殊行为

**假设**: Uno Platform 可能以不同于标准 WinUI 3 的方式处理图标资源。

**证据**:

- Emerald.App (WinUI 3, .NET 8) 项目的图标设置方式相同
- 两个项目都有相同的问题

**状态**: ❓ 未确认

---

### 理论 2: Windows 11 的任务栏图标提取机制

**假设**: Windows 11 可能不从 PE 资源段提取图标，而是使用其他机制。

**证据**:

- 图标已嵌入到 EXE（经验证）
- 文件资源管理器显示正确的图标
- 但任务栏和 Alt+Tab 显示白色图标

**状态**: ❓ 可能性高

---

### 理论 3: 应用标识 (AUMID) 缓存

**假设**: Windows 可能根据应用程序用户模型 ID (AUMID) 缓存任务栏图标。

**证据**:

- 清除图标缓存无效
- 重启电脑无效
- 更改应用标题无效

**可能的解决方案** (未尝试):

```csharp
// 设置自定义 AUMID
SetCurrentProcessExplicitAppUserModelID("Riverside.Emerald.New");
```

**状态**: ❓ 需要验证

---

### 理论 4: 图标资源 ID 问题

**假设**: Windows 任务栏可能查找特定的资源 ID（通常是 ID=1 或 ID=32512）。

**当前状态**: ApplicationIcon 属性应该自动处理这个问题。

**可能的验证方法**:

- 使用 Resource Hacker 打开 Emerald.exe
- 检查 Icon Group 资源的 ID

**状态**: ❓ 需要专业工具验证

---

## 📊 对比：Emerald vs Emerald.App

| 特性              | Emerald (.NET 9, Uno) | Emerald.App (.NET 8, WinUI 3) |
| ----------------- | --------------------- | ----------------------------- |
| 图标嵌入          | ✅ 成功 (32x32)       | ✅ 成功                       |
| AppWindow.SetIcon | ✅ 成功               | ✅ 成功                       |
| 窗口图标          | ✅ 正确               | ✅ 正确                       |
| 任务栏图标        | ❌ 白色               | ❌ 白色                       |
| Alt+Tab 图标      | ❌ 白色               | ❌ 白色                       |

**结论**: 两个项目都有相同的问题，说明这不是框架特定的问题。

---

## 🛠️ 未尝试的可能解决方案

### 1. 使用 Win32 API 直接设置图标

```csharp
[DllImport("user32.dll", CharSet = CharSet.Auto)]
static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

const int WM_SETICON = 0x0080;
const int ICON_SMALL = 0;
const int ICON_BIG = 1;

// 加载图标
var hIcon = LoadImage(...);
SendMessage(hWnd, WM_SETICON, (IntPtr)ICON_BIG, hIcon);
SendMessage(hWnd, WM_SETICON, (IntPtr)ICON_SMALL, hIcon);
```

### 2. 设置应用程序用户模型 ID (AUMID)

```csharp
[DllImport("shell32.dll", SetLastError = true)]
static extern void SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string AppID);

SetCurrentProcessExplicitAppUserModelID("Riverside.Emerald.Launcher");
```

### 3. 使用 .manifest 文件指定图标

创建 `app.manifest` 文件：

```xml
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="Emerald.app"/>
  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings>
      <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true</dpiAware>
    </windowsSettings>
  </application>
</assembly>
```

### 4. 检查是否有多个图标资源

使用 Resource Hacker 检查 EXE 中是否有多个图标资源，Windows 可能在使用错误的资源。

### 5. 使用快捷方式 (.lnk) 指定图标

创建一个快捷方式文件，显式指定图标路径。

### 6. 打包为 MSIX

将应用打包为 MSIX，使用 Package.appxmanifest 中的 VisualElements 配置图标。

---

## 📝 相关代码文件

### 主要文件

1. **Emerald\Emerald.csproj** - 项目配置，包含 ApplicationIcon 设置
2. **Emerald\App.xaml.cs** - 应用启动，调用 SetWindowIcon (第 113 行)
3. **Emerald\Helpers\WindowManager.cs** - SetWindowIcon 方法实现
4. **Emerald\Assets\Icon.ico** - 源图标文件 (12,754 bytes)

### 配置代码片段

**Emerald.csproj:**

```xml
<PropertyGroup>
  <ApplicationIcon>Assets\Icon.ico</ApplicationIcon>
</PropertyGroup>

<ItemGroup>
  <Content Include="Assets\Icon.ico">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </Content>
</ItemGroup>
```

**App.xaml.cs:**

```csharp
protected override void OnLaunched(LaunchActivatedEventArgs args)
{
    MainWindow = builder.Window;
    MainWindow.SetWindowIcon("Assets/Icon.ico"); // 第 113 行
    // ...
}
```

**WindowManager.cs:**

```csharp
public static void SetWindowIcon(this Window window, string iconpath = "icon.ico")
{
    var hWnd = WindowNative.GetWindowHandle(window);
    var windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
    var appWindow = AppWindow.GetFromWindowId(windowId);
  
    // 尝试多个路径
    var possiblePaths = new[]
    {
        Path.Combine(AppContext.BaseDirectory, "Assets", "Icon.ico"),
        // ...
    };
  
    foreach (var path in possiblePaths)
    {
        if (File.Exists(path))
        {
            appWindow.SetIcon(Path.GetFullPath(path));
            Debug.WriteLine($"✓ Window icon set successfully: {path}");
            break;
        }
    }
}
```

---

## 🔗 相关资源

### Microsoft 文档

- [AppWindow.SetIcon Method](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow.seticon)
- [Application Icon (MSBuild)](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props#applicationicon)
- [SetCurrentProcessExplicitAppUserModelID](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-setcurrentprocessexplicitappusermodelid)

### 类似问题

- [WinUI 3 taskbar icon not showing](https://github.com/microsoft/microsoft-ui-xaml/issues/...)
- [Uno Platform icon issues](https://github.com/unoplatform/uno/issues/...)

---

## ❓ 需要帮助的问题

1. **为什么图标已嵌入到 EXE，但任务栏不显示？**

   - 图标提取成功（32x32）
   - 文件资源管理器显示正确
   - 但任务栏和 Alt+Tab 显示白色
2. **AppWindow.SetIcon() 的作用范围是什么？**

   - 只影响窗口图标？
   - 应该影响任务栏图标吗？
3. **Windows 11 的任务栏图标提取机制是什么？**

   - 是否从 PE 资源段提取？
   - 是否有特殊的缓存机制？
   - 是否需要特定的资源 ID？
4. **Uno Platform 是否有特殊的图标处理？**

   - 是否需要特殊配置？
   - 是否有已知的限制？
5. **是否需要使用 AUMID？**

   - 当前应用的 AUMID 是什么？
   - 如何正确设置 AUMID？

---

## 📎 附件和日志

### 完整的应用启动日志

```
[见前面提供的完整日志输出]
✓ Window icon set successfully: D:\...\Assets\Icon.ico
   Icon file size: 12754 bytes
```

### 图标验证脚本输出

```powershell
PS> .\CheckIconInExe.ps1
=== Icon Verification ===
EXE found: D:\DockFiles\programme\VS2022\SuperMC-2\Emerald\bin\Debug\net9.0-windows10.0.26100\Emerald.exe
Size: 415 KB

Testing icon extraction...
OK: Icon extracted successfully!
   Dimensions: 32x32
   Handle: 31656461
```

### 项目结构

```
SuperMC-2/
├── Emerald/                    # .NET 9 + Uno Platform
│   ├── Assets/
│   │   ├── Icon.ico           # 12,754 bytes
│   │   ├── icon_new.png       # 35,556 bytes
│   │   └── AppIcon*.png       # 多个尺寸
│   ├── Emerald.csproj
│   ├── App.xaml.cs            # 调用 SetWindowIcon
│   └── Helpers/
│       └── WindowManager.cs   # SetWindowIcon 实现
│
├── Emerald.App/               # .NET 8 + WinUI 3
│   └── Emerald.App/
│       ├── Assets/
│       │   └── icon.ico       # 相同的图标
│       └── MainWindow.xaml.cs # 也有图标设置代码
│
└── 脚本和文档/
    ├── CheckIconInExe.ps1
    ├── ClearIconCache.ps1
    ├── DiagnoseIconIssue.ps1
    └── [多个 .md 文档]
```

---

## 🎯 寻求帮助

### 理想的解决方案

1. 任务栏显示自定义图标（绿色/蓝色）
2. Alt+Tab 显示自定义图标
3. 解决方案应该稳定且可重现

### 可接受的替代方案

1. 理解为什么会出现这个问题
2. 确认这是否是 Windows 11 / Uno Platform / WinUI 3 的已知限制
3. 找到可行的 workaround（即使不完美）

### 提问渠道建议

- Microsoft Q&A (WinUI 3 / Windows App SDK)
- Uno Platform Discord / GitHub Issues
- Stack Overflow
- Reddit r/dotnet or r/csharp

---

## 📅 时间线

- **开始时间**: [日期]
- **总投入时间**: 3+ 小时
- **尝试次数**: 8+ 种不同方法
- **重启次数**: 2+
- **清除缓存次数**: 5+

---

## ✉️ 联系信息

**项目**: Emerald Minecraft Launcher
**GitHub**: https://github.com/RiversideValley/Emerald
**报告人**: [你的名字/用户名]

---

## 🙏 致谢

感谢任何能够提供帮助或见解的人！这个问题已经困扰了很长时间，我们尝试了所有能想到的常规解决方案。

---

**最后更新**: 2025-01-22
**问题状态**: ❌ 未解决 - 需要外部帮助
