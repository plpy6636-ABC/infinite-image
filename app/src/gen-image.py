"""
赛博朋克图片生成器 - 基于 Pollinations AI（免费、无需 API Key）

用法:
    python gen-image.py "赛博朋克城市夜景"
    python gen-image.py "a cat in space" --width 1024 --height 768
    python gen-image.py "cyberpunk street" --style cyberpunk

依赖:
    pip install requests
"""

import argparse
import sys
import time
import urllib.parse
import urllib.request
import os

# 修复 Windows 控制台 GBK 编码导致 emoji/特殊字符报错
if sys.platform == "win32":
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass

POLLINATIONS_URL = "https://image.pollinations.ai/prompt/{prompt}"


def generate_image(
    prompt: str,
    width: int = 1024,
    height: int = 1024,
    style: str = "photo",
    model: str = "flux",
    seed: int | None = None,
    enhance: bool = False,
    private: bool = True,
    nologo: bool = True,
) -> str:
    """
    调用 Pollinations AI 生成图片，返回本地文件路径。

    参数:
        prompt:   图片描述（中文/英文均可）
        width:    图片宽度（像素）
        height:   图片高度（像素）
        style:    风格 (photo, anime, digital-art, painting, cyberpunk ...)
        model:    模型 (flux, turbo, sdxl ...)
        seed:     随机种子（固定可复现）
        enhance:  是否增强提示词
        private:  是否匿名
        nologo:   是否去水印
    """
    params: dict[str, str | int] = {
        "width": width,
        "height": height,
        "model": model,
        "nologo": "true" if nologo else "false",
    }
    if style and style != "photo":
        params["style"] = style
    if seed is not None:
        params["seed"] = seed
    if enhance:
        params["enhance"] = "true"
    if private:
        params["private"] = "true"

    encoded_prompt = urllib.parse.quote(prompt)
    query = "&".join(f"{k}={v}" for k, v in params.items())
    url = f"{POLLINATIONS_URL}/{encoded_prompt}?{query}"

    # 文件名
    safe_name = "".join(c for c in prompt[:40] if c.isalnum() or c in (" ", "_", "-")).replace(" ", "_").strip("_-") or "image"
    output_path = os.path.join(os.getcwd(), f"{safe_name}.png")

    print(f"🎨 正在生成图片: {prompt}")
    print(f"   尺寸: {width}x{height} | 风格: {style} | 模型: {model}")
    print(f"   URL: {url}")

    start = time.time()
    try:
        req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
        with urllib.request.urlopen(req, timeout=120) as resp:
            if resp.status != 200:
                raise RuntimeError(f"HTTP {resp.status}: {resp.read().decode(errors='ignore')[:200]}")
            with open(output_path, "wb") as f:
                data = resp.read()
                f.write(data)
        elapsed = time.time() - start
        size_kb = os.path.getsize(output_path) / 1024
        print(f"✅ 完成! 耗时 {elapsed:.1f}s | 文件大小 {size_kb:.0f} KB")
        print(f"   保存至: {os.path.abspath(output_path)}")
        return output_path
    except Exception as e:
        print(f"❌ 失败: {e}")
        sys.exit(1)


def list_styles() -> None:
    """列出常用风格供参考"""
    styles = [
        "photo", "anime", "digital-art", "painting", "watercolor",
        "oil-painting", "sketch", "cyberpunk", "fantasy", "comic",
        "3d", "low-poly", "pixel-art", "line-art", "vintage",
    ]
    print("📌 可选风格 (--style):")
    for i, s in enumerate(styles):
        print(f"   {i + 1}. {s}")


def main():
    parser = argparse.ArgumentParser(description="赛博朋克图片生成器（免费、无需 Key）")
    parser.add_argument("prompt", nargs="?", default=None, help="图片描述（中文/英文）")
    parser.add_argument("--width", type=int, default=1024, help="宽度（默认 1024）")
    parser.add_argument("--height", type=int, default=1024, help="高度（默认 1024）")
    parser.add_argument("--style", default="photo", help="风格（默认 photo，用 --styles 列出）")
    parser.add_argument("--model", default="flux", help="模型（默认 flux）")
    parser.add_argument("--seed", type=int, default=None, help="随机种子")
    parser.add_argument("--enhance", action="store_true", help="增强提示词")
    parser.add_argument("--nologo", action="store_true", default=True, help="去水印（默认开启）")
    parser.add_argument("--styles", action="store_true", help="列出所有风格")
    args = parser.parse_args()

    if args.styles:
        list_styles()
        return

    if not args.prompt:
        # 无参数时给个默认赛博朋克示例
        args.prompt = "cyberpunk city street at night, neon lights, rain, cinematic"
        print("（未提供提示词，使用默认赛博朋克示例）\n")

    generate_image(
        prompt=args.prompt,
        width=args.width,
        height=args.height,
        style=args.style,
        model=args.model,
        seed=args.seed,
        enhance=args.enhance,
        nologo=not args.nologo,
    )


if __name__ == "__main__":
    main()
