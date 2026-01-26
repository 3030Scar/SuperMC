方案一（ **GitHub Releases + Velopack** ）是目前 .NET 社区最推崇的桌面应用更新方案。它的前身是著名的 Squirrel.Windows（Discord、Slack、VS Code 早期都在用），而 Velopack 解决了很多前辈的痛点，变得更加轻量且现代。

以下是实现这一方案的详细步骤：

---

### 1. 核心原理

Velopack 不仅仅是一个下载器，它是一套 **完整的安装与更新管理系统** 。

* **发布阶段** ：你使用 Velopack 命令行工具将编译好的 `.exe` 打包成一个 `Release` 包（包含一个 `.nupkg` 文件和一个 `RELEASES` 索引文件）。
* **托管阶段** ：你将这些文件上传到 GitHub 的 Release 页面。
* **运行阶段** ：你的启动器在启动时会通过 GitHub API 检查 `RELEASES` 文件，对比版本号，如果发现新版本，它会下载 **增量包（Delta Package）** 。

---

### 2. 代码集成步骤

#### 第一步：安装 NuGet 包

在你的 C# 项目（WPF, WinForms 或 WinUI3）中安装以下包：

**Bash**

```
dotnet add package Velopack
```

#### 第二步：在 `Main` 方法中初始化

Velopack 需要接管程序的启动逻辑（用于处理安装、卸载和更新时的钩子）。

**C#**

```
public static void Main(string[] args)
{
    // 这一行必须尽可能早地调用
    VelopackApp.Build().Run();

    // 正常的启动逻辑
    RunYourLauncher();
}
```

#### 第三步：编写更新检查代码

你可以在启动器的“设置”页面或启动时调用这段代码：

**C#**

```
using Velopack;
using Velopack.Sources;

public async Task CheckForUpdates()
{
    // 指向你的 GitHub 仓库地址
    var mgr = new UpdateManager(new GithubSource("https://github.com/你的用户名/仓库名", "你的Token(可选)", false));

    // 检查更新
    var newVersion = await mgr.CheckForUpdatesAsync();
    if (newVersion == null) return; // 没有更新

    // 下载更新
    await mgr.DownloadUpdatesAsync(newVersion);

    // 提示用户重启并应用更新
    // mgr.ApplyUpdatesAndRestart(newVersion); 
}
```

---

### 3. 发布流程（打包与上传）

这是最关键的一步，你不再是直接把 `.exe` 丢给用户。

1. **编译程序** ：发布你的项目（例如 `dotnet publish -c Release`）。
2. **使用 vpk 工具打包** ：
   安装 Velopack 命令行工具：`dotnet tool install -g vpk`。
   执行打包命令：
   **Bash**

```
   vpk pack --packId MyLauncher --packVersion 1.0.1 --packDir ./publish --releaseDir ./dist
```

   *这会在 `./dist` 文件夹下生成安装程序和更新所需的文件。*

1. **上传到 GitHub** ：

* 在 GitHub 上创建一个名为 `v1.0.1` 的 Release。
* 将 `./dist` 文件夹里的**所有文件**上传上去。

---

### 4. 为什么这个方案适合你？

* **真正的“增量更新”** ：
  如果你的启动器从 1.0.1 升级到 1.0.2 只改了几行代码，Velopack 会自动计算差异。用户只需要下载几百 KB 的增量包，而不是几十 MB 的整个程序。
* **静默更新** ：
  你可以设置为在后台下载更新，等用户下次打开启动器时，瞬间就变成了新版本，用户体验极佳。
* **无需维护服务器** ：
  GitHub 充当了你的 CDN 和文件服务器。只要 GitHub 在，你的更新功能就永远在线。
* **安装体验** ：
  它会生成一个 Setup.exe，用户双击后几秒钟就装好了（没有复杂的下一步、下一步），并自动在桌面创建快捷方式。

---

### 5. 注意事项

1. **GitHub 访问问题** ：由于众所周知的原因，国内用户访问 GitHub Release 可能会慢。如果你的受众全是国内玩家，建议将 `GithubSource` 换成 `HttpSource`，并把文件放在你的**存储桶**里（方案二的逻辑，但依然使用 Velopack 的打包方式）。
2. **仓库权限** ：如果你的仓库是私有的，需要生成一个 GitHub Personal Access Token (PAT) 并填入代码中。

**你需要我帮你写一个自动化的 GitHub Action 脚本吗？这样你每次推送代码到 GitHub，它就能自动完成打包并发布更新。**
