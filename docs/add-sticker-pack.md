# 查找和添加新表情

## 按需查找动态表情

在项目根目录运行。首次使用时先执行 `python -m pip install -r tools/requirements.txt`。

```powershell
python tools/check_sticker_updates.py
python tools/check_sticker_updates.py --fetch 12
Start-Process .\content\wechat\review\updates\index.html
```

第一条命令只查找链接。第二条也会查新，并从本次检索结果中下载最多 12 个待检查文件，优先处理新发现的链接。只想挑选动图时可直接运行第二、三条命令。

- 来源为 Tenor 的 [Yier Bubu](https://tenor.com/search/yier-bubu-gifs)、[Bubu Dudu](https://tenor.com/search/bubu-dudu-gifs)、[Bubu and Dudu](https://tenor.com/search/bubu-and-dudu-gifs)、[Dudu Bubu](https://tenor.com/search/dudu-bubu-gifs) 和 [Bubu Dudu Love](https://tenor.com/search/bubu-dudu-love-gifs)。只检查搜索页直接列出的 GIF。搜索结果会变动，“首次发现”指本机第一次见到该编号，无法据此判断作者发布时间。访问失败或页面没有可读链接时工具会报错。
- 已收录的 Tenor 表情见 `catalog.tenor.json`。再次查新时，工具会将已收录的文件计入 `built-in`，并从候选页隐藏。追加表情要延续现有编号，不能复用旧编号，否则会影响已保存的停用和互动设置。
- 请保留 `content/wechat/review/updates/`。其中的 `inventory.json` 记录来源、编号和检查结果，`index.html` 汇总通过检查的本地动图。两者都不会随仓库或程序分发。桌宠不会自行联网检查。
- 工具会排除静态图、超出上传限制的文件，以及与内置原图或已下载候选文件完全相同的内容。同一动作换尺寸或重新编码后仍可能出现。请检查角色、底色、重复动作和使用许可。
- 记下候选页上的来源编号即可指定要添加的表情。要在本机使用，先保存选中的 GIF，在桌宠右键菜单打开“表情与互动 · 上传 / 编辑” → “＋ 上传表情”，选择角色或双人同框，填写动作并保存。详见[表情库使用说明](user-sticker-library.md)。上传的图片按原背景显示。

若要随安装包分发，需先确认许可，按下方规范制作独立素材包、编写动作和互动规则并校验。不要将整个候选目录加入发布包。

## 追加微信素材包

先取得可读取的指定文章 HTML。若微信返回“环境异常 / 需要验证”，不要将验证页当作空合集导入，也不要用标题中的数量推断已经下载的素材数。

本次目标文章：用户提供的“布布一二表情包450+大合集（全网最全 保证有你喜欢的）”，链接 https://mp.weixin.qq.com/s/Z9FteIYKrm6JVpc9jD78gA 。当前尚未取得正文；以下为准备好的导入命令，不代表素材已导入。

```powershell
python tools/import_wechat_stickers.py --html article.html --url https://mp.weixin.qq.com/s/Z9FteIYKrm6JVpc9jD78gA --prefix z9 --catalog catalog.z9.json --source-label 微信450合集
```

新编号为 `z9-0001` 起，保持旧 `wx-*` / `gsp-*` 不变。原文件、图集和缩略图写入现有目录，人工审阅联系表写入忽略的 `review/`；不同包不会覆盖对方的编号。

拿到原文件后，先校对每张图的角色、多个时长采样点、实际动作和固定左右关系，再写资料与互动规则。哈希相同的旧素材可以复用已审阅的描述，并明确记录重合情况。

- `catalog.z9.json`：导入结果；未审阅素材保持 `reviewed=false`，不会自动播放。
- `semantics.z9.json`：与基础语义文件一样使用 `entries` 数组，记录动作、另一方可能回应、位置说明及关联。
- `interactions.z9.json`：已审阅的组合，沿用 `interactions` 数组。单人同步搭配必须按一二、布布顺序列出两张单人图，设置触发方与左右要求。
- 整体双人图继续整体播放；不拆分原人物。方向不明确时注明“与左右无关”，不猜测固定站位。

新增文件由运行时按文件名自动合并；`validate_content.py` 也合并所有包校验。不要修改基础 522 项的语义生成输入来挤入新包。
