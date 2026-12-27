# 发布流程 / Release Process

## 中文

由于本仓库不包含《多洛可小镇》游戏本体与 DTMAPI 的二进制程序集，CI 无法独立编译，因此 Release 由维护者本地构建后发布：

1. 本地构建两个 Mod：
   ```bash
   dotnet build -c Release -p:GameDir="<SteamLibrary>\steamapps\common\Doloc Town"
   ```
   分别得到 `mods/ProcessingBatchTuner/bin/Release/Local.ProcessingBatchTuner.dll` 与 `mods/MonsterDropTuner/bin/Release/Local.MonsterDropTuner.dll`。
2. 将两个 DLL 复制到仓库根目录的 `release-assets/`（该目录已通过 `.gitignore` 例外允许提交 DLL）。
3. 提交并推送标签，例如 `git tag v1.2.1 && git push origin v1.2.1`。
4. `.github/workflows/release.yml` 会自动打包 `DolocTown-ConvenientMods-<tag>.zip`（含 DLL、`manifest.json`、`info.json`、README、NOTICE、LICENSE）并创建 GitHub Release，同时把两个 DLL 作为独立附件上传。
5. 也可在 GitHub Actions 页面手动触发 `Publish Mod Release`。

发布前请确认：
- `manifest.json` 与 `info.json` 的版本号与标签一致；
- `README.md` 与 `NOTICE.md` 中的版本与补丁说明已同步更新；
- 变更记录写入 Release Notes。

## English

Because this repository does not include the game binaries or DTMAPI assemblies, CI cannot compile from scratch. Releases are published from local builds:

1. Build both mods locally:
   ```bash
   dotnet build -c Release -p:GameDir="<SteamLibrary>\steamapps\common\Doloc Town"
   ```
2. Copy the two resulting DLLs into `release-assets/` at the repository root (that directory explicitly allows DLLs via a `.gitignore` exception).
3. Commit and push a version tag, e.g. `git tag v1.2.1 && git push origin v1.2.1`.
4. `.github/workflows/release.yml` automatically packages `DolocTown-ConvenientMods-<tag>.zip` (DLLs, `manifest.json`, `info.json`, README, NOTICE, LICENSE) and creates a GitHub Release with both DLLs as standalone assets.
5. The workflow can also be triggered manually from the Actions tab.

Before publishing, verify that versions in `manifest.json` / `info.json` match the tag, that `README.md` and `NOTICE.md` are up to date, and write release notes.
