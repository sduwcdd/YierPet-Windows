"""On-demand GIF discovery. Only write to the ignored local review directory."""
import argparse
import hashlib
import html
import io
import json
import re
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path
from urllib.parse import urljoin, urlsplit

import requests
from bs4 import BeautifulSoup
from PIL import Image

ROOT = Path(__file__).resolve().parents[1] / "content" / "wechat"
REVIEW = ROOT / "review" / "updates"
SOURCES = tuple(f"https://tenor.com/search/{slug}-gifs" for slug in (
    "yier-bubu", "bubu-dudu", "bubu-and-dudu", "dudu-bubu", "bubu-dudu-love"))


def fetch(url, max_bytes):
    try:
        return read_url(url, max_bytes)
    except (requests.ConnectionError, requests.Timeout):
        return read_url(url, max_bytes)


def read_url(url, max_bytes):
    with requests.get(url, stream=True, allow_redirects=False, timeout=(8, 18)) as response:
        if response.status_code != 200:
            raise ValueError(f"HTTP {response.status_code}")
        data = bytearray()
        for chunk in response.iter_content(65536):
            if len(data) + len(chunk) > max_bytes:
                raise ValueError("文件过大")
            data.extend(chunk)
        return bytes(data)


def links(page, content):
    soup = BeautifulSoup(content.decode("utf-8", errors="replace"), "html.parser")
    found = {}
    for image in soup.select('a[href^="/view/"] img[src]'):
        media = image["src"]
        url = urlsplit(media)
        if url.scheme != "https" or url.netloc != "media.tenor.com" or not url.path.lower().endswith(".gif"):
            continue
        detail = urljoin(page, image.find_parent("a")["href"])
        # Stable detail id prevents a changed thumbnail URL from appearing as a new post.
        match = re.search(r"-(\d+)/?$", urlsplit(detail).path)
        if match:
            found[match[1]] = {"page": detail, "media": media, "source": page}
    if not found:
        raise ValueError("未找到可用 GIF，可能需要验证或网页结构已变")
    return found


def inspect_gif(data):
    if not data.startswith((b"GIF87a", b"GIF89a")):
        raise ValueError("不是 GIF")
    with Image.open(io.BytesIO(data)) as image:
        width, height = image.size
        if max(width, height) > 2048:
            raise ValueError("尺寸超出上传上限")
        frames = 0
        first = None
        different = False
        while True:
            try:
                image.seek(frames)
            except EOFError:
                break
            frames += 1
            if frames > 500 or frames * width * height > 160_000_000:
                raise ValueError("帧数或总像素超出上传上限")
            image.load()
            if not different:
                pixels = image.convert("RGBA").tobytes()
                if first is None:
                    first = pixels
                different = pixels != first
        return {"width": width, "height": height, "frames": frames} if different else None


def write_review(folder, records, known):
    cards = []
    for key, item in reversed(list(records.items())):
        digest = item.get("sha256")
        if item.get("status") != "candidate" or not digest or digest in known:
            continue
        known.add(digest)
        name = f"{digest}.gif"
        if not (folder / name).is_file():
            continue
        cards.append(f'<article><img src="{name}" loading="lazy" alt="{key}"><br>'
                     f'<a href="{html.escape(item["page"], quote=True)}">来源 {key}</a> · '
                     f'{item["width"]} × {item["height"]} · {item["frames"]} 帧<br>'
                     f'首次发现 {item["first_seen"][:10]} · <a href="{name}" download>保存 GIF</a></article>')
    (folder / "index.html").write_text(
        '<!doctype html><html lang="zh-CN"><meta charset="utf-8"><title>一二和布布 · 待选动图</title>'
        '<style>body{font:14px/1.8 "Microsoft YaHei UI";background:#faf6f1;color:#46332d;margin:32px}'
        'main{display:grid;grid-template-columns:repeat(auto-fill,minmax(265px,1fr));gap:18px}'
        'article{padding:16px;background:white;border-radius:14px}img{width:100%;height:180px;object-fit:contain;'
        'background:#506272;border-radius:9px}a{color:#166657}</style>'
        f'<h1>待选动态表情 · {len(cards)}</h1><p>仅供本地筛选，未加入桌宠。请核对角色、重复动作及使用许可，'
        '再从表情库上传选中的 GIF。编号可用于指定下一次导入。首次发现日期按世界时记录，不代表发布日期。</p><main>'
        + "".join(cards) + "</main></html>", encoding="utf-8")


def check(limit, folder=REVIEW):
    folder.mkdir(parents=True, exist_ok=True)
    database = folder / "inventory.json"
    records = json.loads(database.read_text(encoding="utf-8")) if database.exists() else {}
    builtins = {a["sha256"] for path in ROOT.glob("catalog*.json")
                for a in json.loads(path.read_text(encoding="utf-8-sig"))["assets"]}
    known = builtins | {r["sha256"] for r in records.values() if "sha256" in r}
    now = datetime.now(timezone.utc).isoformat(timespec="seconds")
    listing = {}
    errors = []
    for page in SOURCES:
        try:
            current = links(page, fetch(page, 4 * 1024 * 1024))
            listing.update(current)
            print(f"{page}  {len(current)} 条")
        except (requests.RequestException, ValueError) as exc:
            errors.append(f"{page} {exc}")
    new = [key for key in listing if key not in records]
    for key, link in listing.items():
        item = records.setdefault(key, {"first_seen": now})
        item.update(link, last_seen=now)
        if "sha256" in item and item["sha256"] not in builtins and not (folder / (item["sha256"] + ".gif")).exists():
            item.pop("status", None)
    pending = [key for key in listing if "status" not in records[key]]
    # Move failed downloads behind untried links so a broken URL cannot block a small batch.
    pending.sort(key=lambda key: records[key]["first_seen"], reverse=True)
    pending.sort(key=lambda key: records[key].get("last_attempt", ""))
    if limit:
        for key in pending[:limit]:
            item = records[key]
            item["last_attempt"] = now
            try:
                data = fetch(item["media"], 50 * 1024 * 1024)
                digest = hashlib.sha256(data).hexdigest()
                target = folder / f"{digest}.gif"
                if digest in builtins or (digest in known and target.is_file()):
                    item.update(status="duplicate", sha256=digest)
                    continue
                info = inspect_gif(data)
                if not info:
                    item.update(status="static")
                    continue
                target.write_bytes(data)
                known.add(digest)
                item.update(status="candidate", sha256=digest, **info)
                print(f"待选 {key}  {info['frames']} 帧  {digest[:12]}")
            except (requests.RequestException, ValueError, OSError, SyntaxError, Image.DecompressionBombError) as exc:
                errors.append(f"{key} {exc}")
    if listing:
        tmp = database.with_suffix(".tmp")
        tmp.write_text(json.dumps(records, ensure_ascii=False, indent=2), encoding="utf-8")
        tmp.replace(database)
        write_review(folder, records, builtins.copy())
    counts = Counter("built-in" if item.get("sha256") in builtins else item.get("status", "pending")
                     for item in records.values())
    print(f"本次检索 {len(listing)}，首次见到 {len(new)}，累计 {dict(counts)}，失败 {len(errors)}")
    for message in errors[:5]:
        print(message)
    return 1 if errors else 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fetch", type=int, default=0, metavar="N", help="下载并检查最多 N 个待选链接，默认只查新")
    args = parser.parse_args()
    if not 0 <= args.fetch <= 100:
        parser.error("--fetch 应在 0 到 100 之间")
    raise SystemExit(check(args.fetch))
