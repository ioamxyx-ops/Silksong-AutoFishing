## 从源码构建 / Build from source

Install BepInEx 5 in your own Windows Steam game directory. Run this command from the repository in PowerShell, replacing the example path with your game directory. 脚本从本地游戏目录读取引用，在 build 目录生成插件并运行离线测试，不会安装插件。

~~~powershell
.\build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Hollow Knight Silksong'
~~~

Output — build/AutoFishing.dll. The game and BepInEx assemblies are external dependencies. Do not redistribute them in this package.
