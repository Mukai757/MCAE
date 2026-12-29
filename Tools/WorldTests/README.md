# 世界生成回归测试

在仓库根目录用 PowerShell 运行，需 .NET 8 SDK 和 Unity 2022.3。测试读取本机 Unity 的数学库，不启动编辑器，也不会读取或改动游戏存档。

```powershell
dotnet run --project .\Tools\WorldTests -c Release
```

Unity 安装路径与项目默认版本不同时，可在 PowerShell 中把 `-UnityData` 指向实际的 `Editor\Data` 目录。

```powershell
.\Tools\WorldTests\Run.ps1 -UnityData 'D:\Unity\2022.3.62f3c1\Editor\Data'
```

进程返回 0 并打印 `PASS` 表示通过。测试直接编译游戏的地形和射线选格代码，覆盖 384 条不同俯角、截断高度及坐标的射线，128 个种子、负坐标和区块边界、起始平地与十种矿点、地下矿物、0 至 255 层边界、编辑后重新载入和分页淘汰。测试中的重载使用内存中的修改记录，实际存档文件及着色器应另用 Windows 独立包验证。
