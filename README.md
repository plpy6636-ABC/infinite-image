# 无限作图 · Infinite Image

> 一个 **26 KB** 的 Windows 单文件 AI 画图工具：中文写提示词，几秒出图，免安装、免注册、无需 API Key。
> 这个仓库同时包含**官网代码**、**程序源码**和**完整文档**。

<p align="right">
  <b>🌐 线上地址</b>：<a href="https://plpy6636-abc.github.io/infinite-image/">https://plpy6636-abc.github.io/infinite-image/</a><br/>
  <b>⬇️ 下载</b>：<a href="https://pan.quark.cn/s/725fef0784b1">夸克网盘（约 500KB）</a>
</p>

![界面截图](site/assets/screenshot.png)

---

## 目录

- [这是什么](#这是什么)
- [仓库结构](#仓库结构)
- [在线预览与部署](#在线预览与部署)
- [快速开始](#快速开始)
- [功能一览](#功能一览)
- [技术实现](#技术实现)
- [从源码编译](#从源码编译)
- [常见问题](#常见问题)
- [免责声明](#免责声明)

---

## 这是什么

市面上的 AI 画图工具大概分三种：网页版要注册充值、本地部署要显卡环境、一键包动辄几个 G 且不知道塞了什么。

这个小工具只想解决一件事：**双击 → 输入一句话 → 图就出来了**。

- 单个 exe，**26 KB**，不装任何运行库
- 中文提示词直接写，不用翻译
- 免费通道出图，服务端限流时**自动排队重试**，不会直接失败
- 图片自动存到 `图片\无限作图`，按「提示词_时间_序号」命名
- 源码随包提供，可自行编译、修改

## 仓库结构

```
infinite-image/
├─ site/                     官网（纯静态，可直接部署）
│  ├─ index.html             单文件站点（HTML + 内联样式 + 少量 JS）
│  └─ assets/                图标、界面截图、示例作品
│
├─ app/                      程序本体
│  ├─ 无限作图.exe            编译好的程序（带图标、已签名）
│  ├─ icon.ico               多尺寸图标
│  ├─ jiahua-code-signing.cer 签名证书（公钥）
│  └─ src/                   源码
│     ├─ ImageGen.cs         主程序（约 800 行，C# WinForms）
│     ├─ IconBuilder.cs      PNG → 多尺寸 ico 生成器
│     ├─ 编译.cmd            一键重新编译
│     └─ gen-image.py        命令行版本（备用，需 Python）
│
├─ docs/                     文档
│  ├─ 技术说明.md            实现细节、踩坑记录
│  └─ 博客文章.md            发布用长文
│
└─ .github/workflows/
   └─ pages.yml              GitHub Pages 自动部署
```

## 在线预览与部署

官网是纯静态的单文件页面，三种部署方式任选：

### 方式一：Cloudflare Pages（推荐，国内外都能访问）

```bash
# 安装 wrangler
npm i -g wrangler

# 登录（浏览器授权一次）
wrangler login

# 部署 site 目录
wrangler pages deploy site --project-name infinite-image
```

部署成功后会得到一个 `https://infinite-image.pages.dev` 之类的地址。

### 方式二：GitHub Pages

推送到 `main` 分支后，在仓库 **Settings → Pages** 里把 Source 设为 **GitHub Actions**，
仓库自带的 `.github/workflows/pages.yml` 会自动构建并发布。

### 方式三：任意静态托管

`site/` 目录直接拖到 Netlify / Vercel / 对象存储（OSS/COS）即可，不需要构建。

### 本地预览

```bash
# 直接用浏览器打开
start site/index.html

# 或者起一个本地服务（推荐，避免相对路径问题）
cd site && python -m http.server 8000
```

> ⚠️ 页面样式使用 Tailwind CDN，**需要联网**才能正常渲染。

## 快速开始

1. 从 `app/无限作图.exe` 双击运行（或从网盘下载完整压缩包）
2. 在「提示词」里写你想要的画面，例如：
   `赛博朋克城市夜景，霓虹灯，雨后街道反光`
3. 选风格、尺寸、数量
4. 点「开始生成」（或按 `Ctrl + Enter`）
5. 图片自动保存到：`C:\Users\<用户名>\Pictures\无限作图`

支持 `Win10 / Win11`，不需要管理员权限，不写注册表、不留后台进程。

## 功能一览

| 能力 | 说明 |
| --- | --- |
| 文生图 | 中英文提示词均可，中文直接写 |
| 风格预设 | 默认 / 赛博朋克 / 写实摄影 / 动漫 / 数字艺术 / 3D / 像素 / 油画 / 水彩 / 素描 |
| 尺寸 | 6 种预设 + 手动 256–2048 任意宽高 |
| 批量 | 单次最多 4 张，独立随机种子 |
| 耗时预估 | 按尺寸与数量估算，界面实时显示 |
| 实时进度 | 「已用 X 秒 / 预计 Y 秒」，限流时显示冷却倒计时 |
| 自动排队 | 命中免费额度时自动倒计时重试，不报错 |
| 自动保存 | `提示词_年月日_时分秒_序号.png`，不覆盖 |
| 绿色免安装 | 单个 exe，无安装程序、无后台常驻 |

## 技术实现

### 出图接口

调用 [Pollinations](https://pollinations.ai) 的免费图像接口，模型固定 `flux`：

```http
GET https://image.pollinations.ai/prompt/<URL 编码的提示词>
    ?width=1024&height=1024&model=flux&nologo=true&private=true&seed=<随机>
    [&style=cyberpunk]
    [&token=<可选>]
```

### 免费额度的“冷却”处理

免费通道限制为 **同一 IP 每 45 秒 1 张**，超频返回 `HTTP 402`：

```json
{"status":402,"success":false,
 "error":{"code":"FREE_LIMIT",
 "message":"Free limit reached: 1 image every 45 seconds per IP. Retry after 38s, ..."}}
```

程序会从响应体里正则提取 `Retry after Ns`，倒计时结束后自动重试，界面显示「免费额度冷却：27 秒后自动重试」。
**限流等待不计入失败次数**，连续点多少次都能排队出图。

### 中文风格词会失灵

只给中文风格词时，模型经常听不懂（写「赛博朋克」出来古风灯笼）。
代码里做了一层英文风格词补全：选「赛博朋克」时实际发送的提示词是

```
赛博朋克城市夜景，霓虹灯，雨后街道反光,
cyberpunk city, neon lights, futuristic, night, rain,
wet reflective street, high contrast, cinematic, ultra detailed
```

中文负责「画什么」，英文负责「什么味儿」。

### 高 DPI 下按钮会消失

WinForms 默认 `AutoScaleMode.Font` 配合 `Anchor = Right`，在缩放 >100% 的屏幕上会把控件挤出窗口。
解决方式是整块布局改用 `TableLayoutPanel` + `FlowLayoutPanel`，由布局引擎计算坐标。

### 多尺寸图标

`.ico` 不是改后缀来的：用 `System.Drawing` 把 2048×2048 的 PNG 缩成 16/24/32/48/64/128/256 七种尺寸，
再按 ICO 格式手工拼容器（`ICONDIR + ICONDIRENTRY + 数据`）。
注意 .NET 自带的 `Icon` 类读不了 PNG 压缩的 ico 条目，所以统一使用 32bpp DIB 编码。

### 数字签名

程序用自签名证书（`CN=jiahua`）做了 Authenticode 签名，有效期至 2031-12-06。
**自签名不会消除 SmartScreen 警告**（不是受信任 CA 签发），只是证明文件未被篡改。
证书公钥见 `app/jiahua-code-signing.cer`，可导入「受信任的根证书颁发机构」以消除本机警告。

## 从源码编译

不需要 Visual Studio，Windows 自带编译器即可：

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe ^
  /target:winexe /platform:anycpu /codepage:65001 /utf8output /optimize+ ^
  /win32icon:icon.ico ^
  /out:"无限作图.exe" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  ImageGen.cs
```

或者直接双击 `app/src/编译.cmd`。

> 源码含中文，**必须带 `/codepage:65001`**，否则编出来的界面是乱码。
> 重新编译会丢失数字签名，需要重新签。

## 常见问题

**Q：真的免费吗？**
A：免费、免注册、不要 API Key。代价是每 45 秒 1 张的频率限制和右下角小水印。

**Q：为什么有时候要等很久？**
A：① 免费额度冷却（固定 45 秒/张）；② 服务端排队。填 Token 可取消冷却。

**Q：怎么去掉水印和限制？**
A：去 `enter.pollinations.ai` 免费注册，把 Token 填进程序的「Token（可选）」框。

**Q：杀毒软件报警？**
A：自签名证书 + 调用子进程，可能触发启发式误报。可自行编译，或导入附带的证书。

**Q：能商用吗？**
A：程序随意使用；但生成图片的版权与商用许可取决于服务提供方条款，请自行确认。

**Q：支持哪些系统？**
A：Windows 10 / 11 64 位实测通过；Win 8.1 / 7 SP1 理论可用（需 .NET Framework 4.5+）。

## 免责声明

- 出图由第三方免费服务提供，其可用性、内容审核与画质均不保证
- 请遵守相关法律法规与平台条款，不要用于生成违法违规内容
- 免费服务可能随时调整策略（限流阈值、是否带水印等），届时可能需要同步更新程序
