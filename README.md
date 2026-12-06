# 无限作图 · 官网

单文件静态站点（一个 `index.html` + `assets/` 图片），无构建步骤、无框架依赖。

## 本地预览

直接双击 `index.html` 用浏览器打开即可。

> 页面样式用 Tailwind CDN（`cdn.tailwindcss.com`），**需要联网**才能正常显示。
> 如果要完全离线，把 Tailwind 换成编译后的 CSS（约 10KB），我可以帮你改。

## 目录

```
website/
├─ index.html        整个站点（HTML + 内联 CSS + 少量 JS）
└─ assets/
   ├─ icon.png       应用图标（256）
   ├─ screenshot.png 程序界面截图（首屏展示）
   ├─ gallery-1.png  示例作品 1
   └─ gallery-2.png  示例作品 2
```

## 部署（任选其一）

### 1. GitHub Pages（免费、适合长期）

```bash
cd website
git init
git add .
git commit -m "site: 无限作图官网"
git branch -M main
git remote add origin https://github.com/<你的用户名>/<仓库名>.git
git push -u origin main
```

然后在仓库 Settings → Pages 里选 `main` 分支根目录，几分钟后就能访问
`https://<用户名>.github.io/<仓库名>/`。

> 顺便说：把源码仓库一起放上去，掘金文章里的"下载链接"就可以换成 GitHub Releases，比网盘链接更稳。

### 2. Vercel / Netlify（拖拽即部署）

- Vercel：`vercel` 命令或网页端导入仓库
- Netlify：把 `website` 文件夹直接拖到 app.netlify.com 的部署区域

### 3. 国内对象存储（访问速度最好）

腾讯云 COS / 阿里云 OSS / 七牛，开启"静态网站托管"，上传整个 `website` 目录即可。
记得绑定已备案的域名（国内机房强制要求）。

### 4. 本地演示

直接 `file://` 打开也行，适合给同事看效果。

## 需要改的地方

| 位置 | 说明 |
|---|---|
| 网盘链接 | 全文搜 `pan.quark.cn/s/725fef0784b1`，共 4 处 |
| 抖音主页 | 全文搜 `douyin.com/user/`，共 3 处（图标、跳转按钮、页脚） |
| 版本号 | 搜 `v1.1`（导航徽章 + 下载卡片） |
| 体积/速度数字 | 搜 `26KB`、`约 7 秒` |
| OG 分享图 | `og:image` 现在是相对路径，部署后建议改成完整 https 地址 |

## 配色

| 用途 | 色值 |
|---|---|
| 背景 | `#07080c` |
| 主渐变 | `#3b82f6 → #7c3aed → #ec4899` |
| 主文字 | `#e8ecf4` |
| 次文字 | `#98a2b3` |
| 卡片描边 | `rgba(255,255,255,.08)` |
