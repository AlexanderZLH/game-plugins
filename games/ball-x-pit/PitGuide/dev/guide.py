"""Build the offline SteamOS and Windows guide from PitGuide's ball and passive TSV files."""

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EXPANSION = {"Beast", "Force", "Water", "Wood"}


def rows(filename):
    text = (ROOT / "src" / filename).read_text(encoding="utf-8-sig")
    return [line.split("\t") for line in text.splitlines() if line.strip()]


def catalogue(name_file, recipe_file, expansion):
    names = rows(name_file)
    labels = dict(names)
    if len(names) != len(labels) or not all(en and zh for en, zh in names):
        raise ValueError(f"Check missing or duplicate identifiers in {name_file}")
    recipes = rows(recipe_file)
    results = set()
    seen = set()
    for result, *parts in recipes:
        key = frozenset(parts)
        if (not 2 <= len(parts) <= 4 or len(key) != len(parts) or key in seen
                or result in key or not (key | {result}) <= labels.keys()):
            raise ValueError(f"Invalid recipe: {parts} → {result}")
        results.add(result)
        seen.add(key)
    basic = labels.keys() - results
    if not expansion <= labels.keys():
        raise ValueError(f"Missing expansion items in {name_file}")

    def reachable(start):
        available = set(start)
        while True:
            new = {out for out, *parts in recipes if set(parts) <= available}
            if new <= available:
                return available
            available.update(new)

    if reachable(basic) != labels.keys():
        raise ValueError(f"Unreachable item in {recipe_file}")
    # A base result can still have an expansion-only alternate recipe.
    base_game = reachable(basic - expansion)
    if expansion & base_game:
        raise ValueError(f"Expansion-only item is reachable from base items in {recipe_file}")
    return {
        "names": labels,
        "basic": sorted(basic),
        "dlc": sorted(labels.keys() - base_game),
        "recipes": recipes,
    }


def build():
    dlc = {key for key, in rows("passive-dlc.tsv")}
    passives = catalogue("passives.tsv", "passive-recipes.tsv", dlc)
    if set(passives["dlc"]) != dlc:
        raise ValueError("Check passive-dlc.tsv against passive-recipes.tsv")
    return {
        "balls": catalogue("balls.tsv", "recipes.tsv", EXPANSION),
        "passives": passives,
    }


PAGE = r'''<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>球比伦战记 · 完整进化树与 SteamOS / Windows 安装指南</title>
<style>
:root{--ink:#162b32;--muted:#56686e;--line:#d9dfdb;--paper:#fffefa;--green:#006b59;--tint:#def3e9;--rust:#963d17;--gold:#fff0da}
*{box-sizing:border-box}
html{scroll-padding-top:14px}
body{margin:0;color:var(--ink);background:#f3f4ee;font:15px/1.6 -apple-system,BlinkMacSystemFont,"Segoe UI","PingFang SC","Microsoft YaHei","Noto Sans CJK SC",sans-serif}
button,input{font:inherit;color:inherit}
button,a,summary{touch-action:manipulation}
button{cursor:pointer;border:0;background:transparent;padding:0;text-align:left}
button:disabled{opacity:.48;cursor:default}
a{color:var(--green);text-underline-offset:4px}
h1,h2,h3,p{margin:0}
:focus-visible{outline:3px solid #df8a40;outline-offset:2px}
.wrap{width:min(1110px,94%);margin:auto}
.bar{color:#f7f4e8;background:var(--ink)}
.bar .wrap,.row,.top,.cmd,.choice,.group,.rule,.eq,.byline{display:flex;align-items:center}
.bar .wrap{min-height:70px;gap:14px}
.bar svg{width:43px;flex:none}
h1{font-size:clamp(18px,2vw,22px);letter-spacing:.035em}
.bar small{color:#9dc4ba;font:600 11px/1.2 ui-monospace,monospace;letter-spacing:.14em}
.bar a{margin-left:auto;color:#aae5cb;font-weight:600;white-space:nowrap;text-decoration:none}
details,.index,.page{background:var(--paper);border:1px solid var(--line);border-radius:14px}
details{margin:20px 0 28px;padding:0 22px}
summary{font-size:17px;cursor:pointer;font-weight:700;padding:14px 0}
summary::marker{color:var(--green)}
.steps{display:grid;grid-template-columns:1.24fr 1.45fr 1fr;gap:25px;border-top:1px solid var(--line);padding:15px 0 13px}
.steps h3{font-size:15px;margin-bottom:4px}
.steps b{color:var(--green);padding-right:7px;font:700 14px ui-monospace,monospace}
.steps p,.note,.rule,footer{color:var(--muted);font-size:14px}
code,.cmd input{font-family:ui-monospace,"SFMono-Regular",Consolas,monospace;overflow-wrap:anywhere}
code{color:var(--ink);font-size:.95em}
.cmd{gap:10px;background:#edf3ee;border-radius:8px;padding:6px 6px 6px 14px}
.cmd input{font-size:14px;min-width:0;width:100%;border:none;background:transparent;padding:3px 0}
.cmd button{background:var(--green);color:white;white-space:nowrap;font-size:14px;padding:8px 16px;border-radius:6px;font-weight:650}
.note{padding:10px 0 15px}
.upgrade{padding:12px 0 0;color:var(--green);font-size:14px}
.top,.row,.group,.byline{justify-content:space-between;gap:10px}
.top{margin:0 0 10px;flex-wrap:wrap}
h2{font-size:23px;line-height:1.4}
.switch{display:inline-flex;padding:3px;border-radius:9px;background:#e3e8e2;gap:3px}
.switch button{padding:6px 15px;border-radius:6px;font-weight:600;font-size:14px}
.switch [aria-pressed=true]{background:var(--ink);color:white}
.kind{width:100%;margin-bottom:10px}
.kind button{flex:1;padding:7px 2px;text-align:center;white-space:nowrap}
.kind [aria-pressed=true]{background:var(--green)}
.rule{align-items:baseline;justify-content:space-between;margin-bottom:16px;gap:8px;flex-wrap:wrap}
#count{font-weight:650;color:var(--green);white-space:nowrap}
.layout{display:grid;grid-template-columns:minmax(255px,30%) 1fr;gap:18px;align-items:start}
.index{position:sticky;top:14px;min-width:0;padding:14px}
#search{background:#f5f6f1;border:1px solid #cfd8d3;width:100%;min-height:44px;padding:8px 12px;border-radius:8px;font-size:16px}
#list{overflow-y:auto;max-height:clamp(185px,calc(100vh - 200px),710px);scrollbar-width:thin;padding:4px 3px;margin:6px -3px 0;overscroll-behavior:contain}
.group{padding:9px 9px 4px;color:var(--muted);font-size:13px;font-weight:600}
.choice{width:100%;gap:7px;min-height:44px;border-radius:7px;padding:6px 9px}
.choice span{font-weight:600}
.choice small{color:var(--muted);font-size:12px;margin-left:auto;text-align:right;overflow-wrap:anywhere}
.gear .choice{display:block;line-height:1.4}
.gear .choice small{display:block;text-align:left}
.choice[aria-current=true]{background:var(--tint);color:var(--green)}
.page{min-width:0;overflow:hidden}
.intro{background:#193837;color:#fffcf1;padding:19px 24px}
.intro small{color:#b6dace;font-size:14px}
.intro h3{font-size:28px;line-height:1.4;margin-top:4px;overflow-wrap:anywhere}
.intro h3 span{display:inline-block;font-size:16px;color:#c6e6d9;font-weight:500;margin-left:10px}
#back{color:#dcf5e9;border:1px solid #739390;padding:4px 12px;font-size:14px;border-radius:7px;flex:none}
.body{padding:0 24px 16px}
.body h3{margin:17px 0 6px;font-size:16px}
.body h3 span{font-size:13px;color:var(--muted);margin-left:8px;font-weight:500}
.empty{color:var(--muted);font-size:14px;margin:9px 0}
.byline{border-bottom:1px solid var(--line);font-size:13px;color:var(--muted);padding:5px 0}
.eq,.byline{display:grid;grid-template-columns:minmax(0,1.45fr) 28px minmax(0,1fr);gap:8px}
.eq{min-height:52px;padding:6px 0;border-bottom:1px solid #e8ebe7}
.eq:last-child{border:none}
.eq div{display:flex;gap:2px 6px;align-items:center;flex-wrap:wrap}
.eq button,.eq strong{min-height:38px;font-weight:600;font-size:16px;display:inline-flex;align-items:center;overflow-wrap:anywhere}
.eq div:last-child>*:first-child{color:var(--green)}
.eq i{color:#67817a;font:normal 19px/1.2 sans-serif}
.eq>i{text-align:center}
.eq em{color:var(--muted);font-style:normal;font-size:14px}
.eq .same{color:var(--muted);font-weight:500}
.path{border-bottom:1px solid #e1e7e3;padding-bottom:1px}
.path:last-child{border:0}
.path>.eq{border:none}
.branches{padding:0 0 7px 19px;position:relative}
.branches>.path{position:relative;background:#eef7f1;border-bottom:1px solid #d5e6dc}
.branches>.path:first-child{border-radius:8px 8px 0 0}
.branches>.path:last-child{border-radius:0 0 8px 8px;border-bottom:none}
.branches>.path:only-child{border-radius:8px}
.branches>.path::before,.branches>.path::after{content:"";position:absolute;left:-14px;width:12px;border-left:2px solid #90bca6;pointer-events:none}
.branches>.path::before{top:0;height:50%;border-bottom:2px solid #90bca6;border-radius:0 0 0 6px}
.branches>.path:first-child::before{top:-6px;height:calc(50% + 6px)}
.branches>.path:not(:last-child)::after{top:0;bottom:-1px}
.branches .eq{min-height:44px;padding:3px 9px}
.branches .eq div:first-child button:first-child{color:var(--green)}
.branches .eq button{font-size:15px}
.eq div>*{max-width:100%}
.sources{background:#fff6e8;border-left:3px solid #d8aa68;border-radius:0 7px 7px 0;padding:7px 12px;margin:0 0 9px;color:#583815}
.branches .sources{margin:0 9px 9px}
.sources .sources{padding:4px 0 4px 9px;margin:1px 0 4px 8px}
.sources h4{margin:0;font-size:13px;line-height:1.5;font-weight:650;color:#87440f}
.source-group+.source-group{border-top:1px solid #eddbbe;margin-top:3px;padding-top:4px}
.source-eq{display:flex;align-items:center;flex-wrap:wrap;gap:0 5px;font-size:14px}
.source-eq button,.source-eq strong{display:inline-flex;align-items:center;min-height:34px;font-weight:550;max-width:100%;overflow-wrap:anywhere}
.source-eq em,.source-eq i{font-style:normal;color:#8b6334}
.source-eq .either{font-size:12px;color:#89532a}
.source-eq i~button{color:#844209;font-weight:700}
.duplicate{font-size:12px;color:#8b4516}
.badge{display:inline-flex;align-items:center;border-radius:4px;font:700 11px/1.5 ui-monospace,monospace;color:var(--rust);background:var(--gold);padding:1px 5px}
footer{margin:22px 0 32px;border-top:1px solid var(--line);padding:14px 0;display:flex;justify-content:space-between;gap:8px 18px;flex-wrap:wrap}
footer a{margin-left:10px}
@media(hover:hover){.choice:hover{background:#ebf3ec}.eq button:hover,.source-eq button:hover,.bar a:hover{text-decoration:underline;text-underline-offset:4px}.cmd button:hover{background:#065343}}
@media(max-width:920px){
  .steps{gap:14px;grid-template-columns:1fr 1fr}
  .steps section:last-child{grid-column:1/-1}
  .layout{gap:12px;grid-template-columns:minmax(208px,32%) 1fr}
  .index{padding:11px}.body{padding:0 16px 14px}.intro{padding:16px}
  .choice span{flex:none}.choice small{font-size:11px}
}
@media(max-width:700px){
  .wrap{width:92%}.bar .wrap{min-height:66px;gap:9px}.bar svg{width:34px}.bar a{font-size:13px}
  .bar small{font-size:10px}.steps,.layout{grid-template-columns:1fr}
  details{margin:14px 0 23px;padding:0 14px}.steps{gap:10px;padding:12px 0}
  .cmd{flex-direction:column;align-items:stretch;padding:9px;gap:7px}
  .cmd input{font-size:clamp(10px,3.1vw,14px);letter-spacing:-.04em}
  .cmd button{text-align:center}.top h2{font-size:21px}.switch button{padding:6px 9px}
  .rule{margin-bottom:10px}.index{position:static}
  #list{max-height:168px;display:grid;grid-template-columns:1fr 1fr;gap:3px}
  .group,.empty{grid-column:1/-1}
  .choice{display:block;line-height:1.4;padding:5px 7px;font-size:14px}
  .choice small{display:block;text-align:left;font-size:11px}
  .intro h3{font-size:24px}.intro h3 span{font-size:14px}
  .eq,.byline{grid-template-columns:minmax(0,1.4fr) 19px minmax(0,1fr);gap:4px}
  .eq button,.eq strong{font-size:15px}.eq>i{font-size:17px}
  .eq div{gap:0 4px}.body{padding:0 13px 12px}
  .branches .eq{padding:4px 7px}
  .branches .eq button{font-size:14px}
  .sources{padding:6px 8px}
  .branches .sources{margin:0 5px 6px}
  .source-eq{gap:0 4px}
  .body h3 span{display:inline-block}
}
</style>
</head>
<body>
<header class="bar"><div class="wrap">
  <svg viewBox="0 0 48 48" aria-hidden="true" fill="none" stroke="#a9e7c9" stroke-width="3.5">
    <circle cx="11" cy="12" r="6"/><circle cx="37" cy="12" r="6"/>
    <path d="M11 22q0 9 13 12 13-3 13-12"/><circle cx="24" cy="34" r="9" fill="#ffb56e" stroke="#162b32"/>
  </svg>
  <div><small>PITGUIDE 1.3.0</small><h1>球比伦战记 · 进化助手</h1></div>
  <a href="#catalog">查配方 ↓</a>
</div></header>
<main class="wrap">
  <details open>
    <summary>安装 Steam 版插件 · SteamOS（Proton）与 Windows x64</summary>
    <div class="steps">
      <section><h3><b>01</b>打开游戏目录</h3><p>退出游戏。SteamOS 先切换到桌面模式，Windows 直接打开 Steam。在库中右键《球比伦战记》，选择「管理 → 浏览本地文件」，找到 <code>Balls.exe</code>。</p></section>
      <section><h3><b>02</b>按现有配置选包</h3><p>首次安装将 <code>PitGuide-1.3.0-Full.zip</code> 内所有内容解压到游戏目录。<code>winhttp.dll</code> 和 <code>Balls.exe</code> 应在同一层。已有 BepInEx 6 Unity.IL2CPP Windows x64 则用 <code>PitGuide-1.3.0-PluginOnly.zip</code>，只添加 <code>BepInEx/plugins/PitGuide</code> 文件夹。请勿覆盖其他加载器或已有的 <code>winhttp.dll</code>。</p></section>
      <section><h3><b>03</b>从 Steam 启动</h3><p>SteamOS 先设置下方启动选项，再沿用原有 Proton 版本。Windows x64 无需填写命令，直接启动（尚未在 Windows 上实机验证）。首次运行或更新后请保持联网，等待初始化完成。</p></section>
    </div>
    <p class="note"><strong>仅 SteamOS（Proton）</strong> 在游戏「属性 → 通用 → 启动选项」粘贴下方整行。已有选项时，请备份并保留原有设置，只合并缺少的 <code>winhttp.dll</code> 覆盖，不要重复 <code>%command%</code>。</p>
    <div class="cmd">
      <input id="command" readonly aria-label="仅 SteamOS 使用的 Proton 启动选项" value='WINEDLLOVERRIDES="winhttp.dll=n,b" %command%'>
      <button id="copy" type="button" aria-live="polite">复制启动选项</button>
    </div>
    <p class="upgrade"><b>已装 1.0.0 至 1.2.3？</b> 退出游戏，用纯插件包里的新版文件替换 <code>BepInEx/plugins/PitGuide/PitGuide.dll</code> 即可。保留原有加载器、配置和启动选项，只留一份插件。</p>
    <p class="note"><b>游戏内查看</b>　升级时用方向键或左摇杆高亮球体或被动装备，右侧会展开进化树。用右摇杆上下翻看。第一层每行的第一个图标是当前选中项，往右依次是搭档和进化结果。沿树线可查看下一步进化和搭档来源。两种模式都不显示等级，只列进化路线。要停用插件，请退出游戏并移走 <code>BepInEx/plugins/PitGuide</code> 文件夹。</p>
    <p class="note"><b>中文模式</b>　简体和繁体中文界面均显示简体文字与图标。优先使用游戏原生中文字体，缺字时用内置字形补足。绿色名称表示已持有，橙色「另需」表示还要再准备一份，蓝色「来源」和「也可用」列出搭档的配方。</p>
    <p class="note"><b>纯图标模式</b>　英文和其他已识别的非中文界面使用图标、加号、等号和树线。材料图标的绿色底色表示已持有，整行绿色表示所需搭档都已持有。橙色短线表示另需一份，蓝色竖线标出搭档来源，结果图标上的紫色角标表示涉及 DLC。</p>
    <p class="note"><b>语言识别</b>　插件先读取游戏的 I2 语言设置，再从界面文字判断。若仍无法识别，沿用上次识别的模式，首次默认中文。若中文无法显示，则切到纯图标模式。纯图标模式会跳过图标不全的配方，可在下方的中文离线指南中查询。</p>
  </details>
  <section id="catalog" aria-label="离线进化树">
    <div class="top">
      <h2>离线进化树</h2>
      <div class="switch" role="group" aria-label="配方范围">
        <button type="button" id="base" aria-pressed="false">仅本体</button>
        <button type="button" id="full" aria-pressed="true">含 DLC</button>
      </div>
    </div>
    <div class="rule"><p>本页为中文离线指南。浅绿色是后续进化，浅黄色是材料来源。两边用到同一材料时需分别备齐。</p><span id="count"></span></div>
    <div class="layout">
      <aside class="index">
        <div class="switch kind" role="group" aria-label="物品类型">
          <button type="button" id="balls" aria-pressed="true">球体</button>
          <button type="button" id="passives" aria-pressed="false">被动装备</button>
        </div>
        <input type="search" id="search" placeholder="搜索中英文名称" aria-label="搜索中英文名称" autocomplete="off" enterkeyhint="search">
        <div id="list" aria-label="搜索结果"></div>
      </aside>
      <article class="page" id="page">
        <div class="intro">
          <div class="row"><small id="type"></small><button id="back" disabled>← 返回上一个</button></div>
          <h3 id="name" aria-live="polite"></h3>
        </div>
        <div class="body" id="routes"></div>
      </article>
    </div>
    <noscript>请在浏览器中启用 JavaScript 以查看本地配方。</noscript>
  </section>
  <footer>
    <span>本页供离线参考，实际名称、解锁条件和可用配方以游戏为准。</span>
    <span>资料来源<a href="https://dood.gg/zh/ball-x-pit/evolution/" target="_blank" rel="noopener noreferrer">dood 中文</a><a href="https://github.com/tomaskir/ball-x-pit-companion/blob/main/docs/research/game-mechanics.md" target="_blank" rel="noopener noreferrer">tomaskir</a></span>
  </footer>
</main>
<script type="application/json" id="data">__CATALOGUE__</script>
<script>
'use strict';
const $ = id => document.getElementById(id);
const catalog = JSON.parse($('data').textContent);
const defaults = { balls: 'Burn', passives: 'Diamond Hilted Dagger' };
const tidy = s => s.normalize('NFKC').toLowerCase().replace(/[\s()·'’‘-]+/g,'');
let names, basic, dlc, recipes, all, texts, category, item;
const expansion = row => row.some(key => dlc.includes(key));
let selected, includeDlc = true, available, current, trails = [];
const byPart = new Map(), byResult = new Map();

function setCategory(kind) {
  if (kind === category) return;
  category = kind;
  item = kind === 'balls' ? '球' : '装备';
  ({ names, basic, dlc, recipes } = catalog[kind]);
  all = Object.keys(names).sort((a,b) => names[a].localeCompare(names[b], 'zh-CN'));
  texts = new Map(all.map(s => [s, [tidy(s),tidy(names[s])]]));
  selected = defaults[kind];
  trails = [];
  for (const id of Object.keys(catalog)) $(id).setAttribute('aria-pressed',String(id === kind));
  $('search').value = '';
  $('search').placeholder = '搜索中英文' + item + '名';
  $('list').className = kind === 'passives' ? 'gear' : '';
  setScope(includeDlc);
}

function node(tag, text, cls) {
  const el = document.createElement(tag);
  if (text !== undefined) el.textContent = text;
  if (cls) el.className = cls;
  return el;
}

function choose(key, remember = true) {
  if (key !== selected && remember) trails.push(selected);
  selected = key;
  $('search').value = '';
  renderList(true);
  renderPage();
  const rect = $('page').getBoundingClientRect();
  if (rect.top < 0 || rect.top > innerHeight - 230) $('page').scrollIntoView({block:'start'});
}

function renderList(reveal) {
  const query = tidy($('search').value);
  const matches = available.filter(k => texts.get(k).some(t => t.includes(query)));
  const list = $('list');
  list.replaceChildren();
  let active;
  for (const group of [true,false]) {
    const subset = matches.filter(k => basic.includes(k) === group);
    if (!subset.length) continue;
    const head = node('div',(group ? '基础' : '进化') + item,'group');
    head.append(node('span',subset.length));
    list.append(head);
    for (const k of subset) {
      const button = node('button',undefined,'choice');
      button.append(node('span',names[k]),node('small',k));
      button.onclick = () => choose(k);
      if (selected === k) {
        button.setAttribute('aria-current','true');
        active = button;
      }
      list.append(button);
    }
  }
  if (!matches.length) list.append(node('p','没有匹配的' + item + '。试试英文名或切换查找范围。','empty'));
  if (!reveal || !active) { list.scrollTop = 0; return; }
  const a = active.getBoundingClientRect(), b = list.getBoundingClientRect();
  if (a.top < b.top || a.bottom > b.bottom) list.scrollTop += a.top - b.top - list.clientHeight/2 + a.height/2;
}

function link(key) {
  if (key === selected) return node('strong',names[key],'same');
  const button = node('button',names[key]);
  button.title = key;
  button.onclick = () => choose(key);
  return button;
}

// Track ancestors on this branch only. Parallel recipes may reach the same result.
function branches(key, ancestors = new Set()) {
  const path = new Set(ancestors);
  path.add(key);
  return (byPart.get(key) || [])
    .filter(([out]) => !path.has(out))
    .map(([out,...materials]) => ({
      out,
      materials: [key, ...materials.filter(m => m !== key)],
      next: branches(out,path),
    }))
    .sort((a,b) => b.next.length - a.next.length ||
      Number(expansion(a.materials)) - Number(expansion(b.materials)));
}

function equation({out,materials}) {
  const row = node('div',undefined,'eq');
  const from = node('div'), to = node('div');
  materials.forEach((key,i) => {
    if (i) from.append(node('em','+'));
    from.append(link(key));
  });
  to.append(link(out));
  if (expansion(materials) || dlc.includes(out)) to.append(node('span','DLC','badge'));
  row.append(from,node('i','→'),to);
  return row;
}

// Work backwards through the other ingredients only. No outbound links are
// followed here, so a partner's unrelated uses cannot leak into the tree.
function drawSources(container, materials, trail, used, title) {
  const box = node('div',undefined,'sources');
  box.append(node('h4',title));
  let found = false;
  for (const key of new Set(materials)) {
    if (trail.has(key)) continue;
    const path = new Set(trail);
    path.add(key);
    const ways = (byResult.get(key) || []).filter(([, ...parts]) => !parts.some(p=>path.has(p)));
    if (!ways.length) continue;
    const group = node('div',undefined,'source-group');
    group.setAttribute('data-result',key);
    ways.forEach(([out,...parts],i) => {
      const row = node('div',undefined,'source-eq');
      if (i) row.append(node('span','或','either'));
      parts.forEach((part,index) => {
        if (index) row.append(node('em','+'));
        row.append(link(part));
      });
      row.append(node('i','→'),link(out));
      if (expansion(parts) || dlc.includes(out)) row.append(node('span','DLC','badge'));
      const again = parts.filter(k=>used.has(k));
      if (again.length) row.append(node('span',again.map(k=>names[k]).join('、')+'需另备','duplicate'));
      group.append(row);
      drawSources(group,parts,path,used,'材料来源');
    });
    box.append(group);
    found = true;
  }
  if (found) container.append(box);
}

function drawBranches(container, rows, previous = new Set()) {
  for (const branch of rows) {
    const path = node('div',undefined,'path');
    path.append(equation(branch));
    const used = new Set([...previous,...branch.materials]);
    drawSources(path,branch.materials.slice(1),new Set([branch.out]),used,'搭档来源');
    if (branch.next.length) {
      const children = node('div',undefined,'branches');
      children.setAttribute('role','group');
      children.setAttribute('aria-label',names[branch.out] + '的后续进化');
      drawBranches(children,branch.next,used);
      path.append(children);
    }
    container.append(path);
  }
}

function section(heading, rows, incoming) {
  const area = $('routes');
  const label = node('h3',heading);
  label.append(node('span',rows.length + (incoming ? ' 条' : ' 条直接配方')));
  area.append(label);
  if (!rows.length) {
    const more = !includeDlc && recipes.some(([, ...parts]) => parts.includes(selected));
    area.append(node('p',more ? '仅在 DLC 中有后续配方，切换到「含 DLC」即可查看。' :
      '当前范围内没有后续进化配方。','empty'));
    return;
  }
  const header = node('div',undefined,'byline');
  header.append(node('span','所需材料'),node('span'),node('span','进化结果'));
  area.append(header);
  if (incoming) {
    for (const [out,...materials] of rows) {
      area.append(equation({out,materials}));
      drawSources(area,materials,new Set([out]),new Set(materials),'材料来源');
    }
  } else drawBranches(area,rows);
}

function renderPage() {
  $('back').disabled = !trails.length;
  $('name').replaceChildren(document.createTextNode(names[selected]), node('span',selected));
  $('type').textContent = (dlc.includes(selected) ? 'DLC · ' : '') +
    (basic.includes(selected) ? '基础' : '进化') + item + '　点击名称继续查';
  const outgoing = branches(selected);
  const incoming = byResult.get(selected) || [];
  $('routes').replaceChildren();
  if (incoming.length) section('如何合成',incoming,true);
  section(names[selected] + '的进化树',outgoing,false);
}

function setScope(full) {
  includeDlc = full;
  available = all.filter(k => includeDlc || !dlc.includes(k));
  current = recipes.filter(row => includeDlc || !expansion(row));
  byPart.clear();
  byResult.clear();
  for (const row of current) {
    if (!byResult.has(row[0])) byResult.set(row[0],[]);
    byResult.get(row[0]).push(row);
    for (const material of row.slice(1)) {
      if (!byPart.has(material)) byPart.set(material,[]);
      byPart.get(material).push(row);
    }
  }
  for (const ways of byResult.values())
    ways.sort((a,b) => Number(expansion(a)) - Number(expansion(b)));
  trails = trails.filter(k => available.includes(k));
  if (!available.includes(selected)) selected = trails.pop() || defaults[category];
  $('base').setAttribute('aria-pressed',String(!full));
  $('full').setAttribute('aria-pressed',String(full));
  $('count').textContent = available.length + ' 种' + item + ' · ' + current.length + ' 条配方';
  renderList(true);
  renderPage();
}

$('search').oninput = () => renderList(false);
$('search').onkeydown = e => {
  if (e.key !== 'Enter' || e.isComposing) return;
  const query = tidy(e.target.value);
  const exact = available.find(k => texts.get(k).includes(query));
  if (exact) choose(exact);
  else $('list').querySelector('button')?.click();
};
$('base').onclick = () => setScope(false);
$('full').onclick = () => setScope(true);
$('balls').onclick = () => setCategory('balls');
$('passives').onclick = () => setCategory('passives');
$('back').onclick = () => { if (trails.length) choose(trails.pop(),false); };
$('command').onclick = e => e.target.select();
let reset;
$('copy').onclick = async () => {
  const input = $('command');
  let copied = false;
  try {
    await navigator.clipboard.writeText(input.value);
    copied = true;
  } catch {
    input.focus();
    input.select();
    try { copied = document.execCommand('copy'); } catch {}
  }
  $('copy').textContent = copied ? '已复制' : '已选中，请手动复制';
  clearTimeout(reset);
  reset = setTimeout(() => $('copy').textContent = '复制启动选项',3000);
};
setCategory('balls');
</script>
</body>
</html>
'''


if __name__ == "__main__":
    data = build()
    payload = json.dumps(data, ensure_ascii=False, separators=(",", ":")).replace("<", r"\u003c")
    output = ROOT / "掌机指南.html"
    output.write_text(PAGE.replace("__CATALOGUE__", payload), encoding="utf-8")
    print(output)
    for category, table in data.items():
        print(f"{len(table['names'])} {category}, {len(table['recipes'])} recipes")
