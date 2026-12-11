# P2P 隧道助手

Windows 端的 frp 隧道管理器，用来在外网访问家里的 NAS、远程电脑，或把本机端口安全地暴露给另一台设备。

底层使用 [frp](https://github.com/fatedier/frp)。默认 `XTCP`：先由云服务器交换地址，打洞成功后两端直连，不消耗服务器流量；打洞失败时可以自动切换到 `STCP` 或 `TCP` 中转。

![P2P 隧道助手界面](docs/preview.png)

## 功能

- 一个程序同时管理「访问端」和「被控端」。
- 多配置档：每个配置档一套服务器、密码和访问端隧道；切换配置档不会停止旧档已经建立的连接。
- 多云服务器：可保存多台 frps，随时切换。
- `XTCP` 直连优先，支持 `STCP` 服务器中继和 `TCP` 端口转发。
- 每条隧道独立启停、独立状态灯、独立日志。
- 支持整机连接密码，也支持单条隧道覆盖密码。
- 支持隧道级「软件启动时自动运行」。
- 支持开机自启动、关闭窗口最小化到托盘。
- 支持被控端 `rdp-3389` 初始模板。
- 深色界面，按系统 DPI 缩放；窗口变窄时状态和操作区自动换行。
- 配置和运行日志都保存在本机，不依赖第三方账号。

## 两种角色

```text
访问端（你的电脑）  ── frpc visitor ──┐
                                      ├── frps / XTCP 打洞 ── 被控端（NAS / 远程电脑）
被控端（被访问设备）── frpc proxy ────┘                          └── 本地服务，如 3389 / 5666 / 22
```

- **访问端**：把远端服务的端口映射到本机。例如把 NAS 的 Web 服务映射到本机 `127.0.0.1:8100`。
- **被控端**：把本机端口暴露出去。例如把当前 Windows 的 `3389` 暴露为 `rdp-3389`。
- 被控端属于“当前这台电脑”，所有配置档共用一份；切换配置档只切换访问端。
- NAS 上如果没有 Windows 环境，可以在 NAS 的 Docker 或系统服务里直接运行 `frpc`，配置与本文的隧道名称、密码保持一致。

## 环境要求

| 项目 | 要求 |
| --- | --- |
| Windows | Windows 10 / 11，x64 |
| .NET | .NET Framework 4.x（Windows 10/11 自带 4.8） |
| frps | 已部署的 frp 服务端，默认 `bindPort=7000` |
| 网络 | 电脑能访问云服务器的 frps 端口 |

服务端可以用同系列的 [FrpsDeployer](https://github.com/hexuedong1117/frps-deployer) 一键部署；也可以使用已有的 frps。

## 安装

仓库的 `dist/` 提供三种方式：

- `P2P-Tunnel-Assistant-Setup-v2.3.5.exe`：带安装界面，安装位置可改。
- `P2P-Tunnel-Assistant-v2.3.5-portable.zip`：绿色版压缩包，解压后运行 `P2PTunnel.exe`。
- `P2PTunnel.exe` + `frpc.exe`：绿色版两个文件，放在同一目录直接运行。

静默安装：

```powershell
.\P2P-Tunnel-Assistant-Setup-v2.3.5.exe /S
.\P2P-Tunnel-Assistant-Setup-v2.3.5.exe /S /D=D:\P2PTunnel
```

程序没有数字签名，Windows SmartScreen 可能提示“已保护你的电脑”，选择“更多信息 → 仍要运行”。

## 快速开始

1. 在云服务器部署 frps，记住地址、`bindPort` 和 `auth.token`。
2. 打开程序，在「云服务器」里新增服务器：地址、端口、Token。
3. 新建一个配置档，设置整机连接密码。
4. 在「访问端」新增隧道：
   - 名称：与服务端或被控端的代理名称一致，例如 `nas-web`
   - 类型：`xtcp`
   - 本机端口：`8100`
   - 远端名称：`nas-web`
5. 如果被控端是 Windows，在「被控端」新增隧道，默认会预填 `rdp-3389`。
6. 点「全部启动」或单条「启动」。
7. 状态变为 `运行中 · 直连 XTCP` 后，在本机访问 `http://127.0.0.1:8100`。

> 状态显示“直连 XTCP”表示打洞成功，不需要先手动访问本地端口；程序启动后会主动探测本地监听端口。

## 连接方式

| 类型 | 说明 | 流量路径 |
| --- | --- | --- |
| `XTCP` | 点对点直连，速度最快 | 打洞成功后两端直连 |
| `STCP` | 服务器中继，适合同步 NAT / 打洞失败 | 经过 frps |
| `TCP` | 服务器端口转发，仅被控端可选 | 经过 frps，需要放行远程端口 |
| `UDP` | 服务器 UDP 转发，仅被控端可选 | 经过 frps |

`XTCP` 打洞失败时可以按设置自动切换：

- **关闭**：只使用 XTCP，失败就报错。
- **STCP 服务器中继（推荐）**：复用 frps 的 7000 端口，不需要额外放行端口，但流量走服务器计费。
- **TCP 服务器端口转发**：需要在云安全组放行中转端口，并且被控端存在同名 TCP 代理。

## 配置档与启停规则

- 每个配置档保存一套访问端配置；切换配置档只切换显示，不会停止旧档已经建立的连接。
- 被控端只有一份，所有配置档共用；删除被控端所属的配置档后，会自动挂到剩余的第一个配置档。
- 「全部启动 / 全部停止」作用于当前配置档的访问端，加上本机被控端，不影响其他配置档的访问端。
- 关闭程序或退出时会停止所有隧道进程。
- 单条隧道停止、全部停止、退出程序都会结束对应的 `frpc.exe`；异常退出留下的孤儿进程会在下次启动时清理。

## 设置

左下角「设置」支持：

- 关闭窗口时最小化到托盘。
- 开机自启动：只负责打开程序，是否连接隧道由每条隧道的「软件启动时自动运行」决定。
- 程序启动时自动连接全部隧道。
- XTCP 打洞失败时的默认中转策略。
- 日志保留天数、STUN 服务器、带宽限制等高级选项。

## 数据与安全

配置保存在：

```text
%APPDATA%\P2PTunnel\config.json
%APPDATA%\P2PTunnel\run\
```

注意：

- 当前版本 `config.json` 中的 Token 和连接密码没有额外加密，请保护好 Windows 账户和磁盘；不要把该文件提交到 Git 或发给别人。
- 建议使用强 Token 和强连接密码，不要使用示例值。
- frps 面板默认只监听 `127.0.0.1`，不要直接暴露到公网；需要查看时用 SSH 隧道。
- 远程桌面 `3389` 暴露到公网风险较高，建议配合强密码、网络级认证、来源 IP 限制，或改用 Tailscale / WireGuard。
- 本工具只应用于你拥有或已获授权的设备。

## 从源码构建

需要 Windows 和 .NET Framework 4.x 的 `csc.exe`。仓库提供 `build.ps1`，也可以手动执行：

```powershell
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$ref = "C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8.1"

& $csc /nologo /noconfig /target:winexe /platform:anycpu /optimize+ `
  /out:dist\P2PTunnel.exe `
  /win32icon:assets\app.ico `
  /resource:assets\AppLogo.png,AppLogo.png `
  /r:$ref\System.dll `
  /r:$ref\System.Core.dll `
  /r:$ref\System.Windows.Forms.dll `
  /r:$ref\System.Drawing.dll `
  /r:$ref\System.Management.dll `
  /r:$ref\System.Web.Extensions.dll `
  src\P2PTunnel.cs
```

安装程序：

```powershell
& $csc /nologo /noconfig /target:winexe /platform:anycpu /optimize+ `
  /out:dist\P2P-Tunnel-Assistant-Setup-v2.3.5.exe `
  /win32icon:assets\app.ico `
  /resource:dist\P2PTunnel.exe,app.exe `
  /resource:dist\frpc.exe,frpc.exe `
  /r:$ref\System.dll `
  /r:$ref\System.Core.dll `
  /r:$ref\System.Windows.Forms.dll `
  /r:$ref\System.Drawing.dll `
  src\Setup.cs
```

`frpc.exe` 使用 frp `0.61.0`，随安装包一起分发。

## 目录结构

```text
p2p-tunnel-assistant/
├─ src/
│  ├─ P2PTunnel.cs          # 主程序
│  └─ Setup.cs              # 安装/卸载程序
├─ assets/
│  ├─ AppLogo.png
│  └─ app.ico
├─ dist/
│  ├─ P2PTunnel.exe
│  ├─ frpc.exe
│  └─ P2P-Tunnel-Assistant-Setup-v2.3.5.exe
├─ docs/
│  └─ preview.png
├─ build.ps1
├─ THIRD_PARTY_NOTICES.md
└─ README.md
```

## 已知限制

- 目前只有 Windows 客户端；NAS 需要自行运行 frpc，手机端需要 frpc 客户端或 Tailscale 等方案。
- 配置文件的 Token 和密码没有加密。
- 没有内置流量统计。
- 不会自动修改云安全组，端口需要手动放行。
- 安装包没有代码签名。

## 第三方组件

- [frp](https://github.com/fatedier/frp)：Apache License 2.0，仓库内附带 `frpc.exe 0.61.0`。
- 详细许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

## License

本仓库暂未附加开源许可证，默认保留所有权利。第三方组件遵循其各自许可证；如需将本项目用于分发或商业用途，请先补充合适的许可证。
