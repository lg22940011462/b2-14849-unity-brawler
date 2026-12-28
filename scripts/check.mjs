#!/usr/bin/env node
// 《雨巷码头》独立验收脚本。仅依赖 Node 24 内置模块。
// 用法：node scripts/check.mjs [--only structure|edit|play|build|demo|trace|provenance]
//                             [--target reference|starter|<工程路径>] [--report <文件>]
// 退出码：0 全部通过；1 有检查未通过；2 环境/运行错误（崩溃、编译失败、缺结果文件等）；3 参数错误。

import { spawn, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const UNITY_VERSION = '6000.7.1f1';
const ORDER = ['structure', 'provenance', 'trace', 'edit', 'play', 'build', 'demo'];
const MARKER = '.alleydock-verifier-copy';
const STATUS_TEXT = { pass: '通过', fail: '未通过', incomplete: '未能完全判定（不算通过）', error: '运行错误' };

// ---------- 通用 ----------

const rel = (p) => {
  const r = path.relative(ROOT, p);
  return r && !r.startsWith('..') && !path.isAbsolute(r) ? r.replaceAll('\\', '/') : p;
};
const read = (p) => fs.readFileSync(p, 'utf8').replace(/^\uFEFF/, '');
const exists = (p) => fs.existsSync(p);
const result = (status, message, extra = {}) => ({ status, message, failures: [], counts: {}, ...extra });

class InfraError extends Error {}

function walk(dir, out = []) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) walk(p, out);
    else out.push(p);
  }
  return out;
}

/** 只删除仓库 build/ 目录内的内容。 */
function removeBuildOutput(p) {
  const r = path.relative(path.join(ROOT, 'build'), p);
  if (!r || r.startsWith('..') || path.isAbsolute(r)) throw new InfraError(`拒绝删除 build/ 之外的路径：${p}`);
  fs.rmSync(p, { recursive: true, force: true, maxRetries: 5, retryDelay: 500 });
}

// ---------- 子进程 ----------

let activeChild = null;
const cleanups = new Set();

function killTree(child) {
  if (!child || child.exitCode !== null) return;
  // 只结束本脚本自己启动的进程及其子进程。
  if (process.platform === 'win32') spawnSync('taskkill', ['/pid', String(child.pid), '/T', '/F'], { stdio: 'ignore' });
  else child.kill('SIGKILL');
}

for (const signal of ['SIGINT', 'SIGTERM', 'SIGHUP']) {
  process.on(signal, () => {
    killTree(activeChild);
    for (const c of cleanups) c();
    process.exit(2);
  });
}

function run(exe, args, { timeoutMs, env } = {}) {
  return new Promise((resolve) => {
    const started = Date.now();
    let timedOut = false;
    const child = spawn(exe, args, { stdio: 'ignore', env: env ?? process.env, windowsHide: false });
    activeChild = child;
    const timer = setTimeout(() => { timedOut = true; killTree(child); }, timeoutMs);
    const done = (code, spawnError) => {
      clearTimeout(timer);
      activeChild = null;
      resolve({ code, timedOut, spawnError, seconds: (Date.now() - started) / 1000 });
    };
    child.on('error', (e) => done(null, e));
    child.on('exit', (code) => done(code));
  });
}

// ---------- Unity ----------

function findUnity() {
  if (process.env.UNITY_PATH) {
    if (!exists(process.env.UNITY_PATH)) throw new InfraError(`UNITY_PATH 指向的编辑器不存在：${process.env.UNITY_PATH}`);
    return process.env.UNITY_PATH;
  }
  const candidates = [
    path.join(process.env.ProgramFiles ?? 'C:\\Program Files', 'Unity', 'Hub', 'Editor', UNITY_VERSION, 'Editor', 'Unity.exe'),
  ];
  const found = candidates.find(exists);
  if (!found) throw new InfraError(`找不到 Unity ${UNITY_VERSION}，请设置环境变量 UNITY_PATH。已查找：${candidates.join('；')}`);
  return found;
}

function requireProject(target) {
  for (const d of ['Assets', 'ProjectSettings', 'Packages']) {
    if (!exists(path.join(target, d))) throw new InfraError(`目标不是 Unity 工程（缺少 ${d}/）：${rel(target)}`);
  }
  const lock = path.join(target, 'Temp', 'UnityLockfile');
  if (exists(lock)) {
    try {
      fs.closeSync(fs.openSync(lock, 'r+'));
    } catch {
      throw new InfraError(`目标工程正被另一个 Unity 打开，请关闭后重试：${rel(target)}`);
    }
  }
}

function diagnoseLog(logFile) {
  const log = exists(logFile) ? read(logFile) : '';
  const compile = [...new Set(log.split(/\r?\n/).filter((l) => /error CS\d+/.test(l)).map((l) => l.trim()))];
  if (compile.length) {
    const mine = compile.some((l) => l.includes('VerifierTests'));
    return { kind: '编译错误' + (mine ? '（验收测试与目标公开接口不匹配，见第 9 节）' : ''), lines: compile.slice(0, 15) };
  }
  if (/Scripts have compiler errors/i.test(log)) return { kind: '编译错误', lines: [] };
  if (/another Unity instance is running/i.test(log)) return { kind: '工程已被另一个 Unity 打开', lines: [] };
  if (/Crash!!!|Native Crash Reporting|Fatal Error!/i.test(log)) return { kind: 'Unity 崩溃', lines: [] };
  if (/No valid Unity Editor license/i.test(log)) return { kind: 'Unity 许可证不可用', lines: [] };
  return null;
}

// ---------- structure ----------

function checkStructure() {
  const files = ['REQUIREMENTS.md', 'ACCEPTANCE.md', 'ENVIRONMENT.md', 'README.md', 'PROVENANCE.md', 'LICENSE', 'DESIGN_LOG.md', 'AI_PROCESS.md',
    'starter/Assets/Scenes/Main.unity', 'reference/Assets/Scenes/Main.unity'];
  const dirs = ['starter', 'reference', 'verifier', 'agent-playtest'];
  const failures = [];
  for (const f of files) {
    const p = path.join(ROOT, f);
    if (!exists(p) || !fs.statSync(p).isFile()) failures.push(`缺少文件 ${f}`);
    else if (fs.statSync(p).size === 0) failures.push(`文件为空 ${f}`);
  }
  for (const d of dirs) {
    const p = path.join(ROOT, d);
    if (!exists(p) || !fs.statSync(p).isDirectory()) failures.push(`缺少目录 ${d}/`);
  }
  const total = files.length + dirs.length;
  return result(failures.length ? 'fail' : 'pass', `${total - failures.length}/${total} 项存在`,
    { failures, counts: { total, passed: total - failures.length, failed: failures.length } });
}

// ---------- provenance ----------

function splitCell(cell) {
  const ticked = [...cell.matchAll(/`([^`]+)`/g)].map((m) => m[1]);
  if (ticked.length) return ticked;
  const out = [];
  let depth = 0, cur = '';
  for (const ch of cell.replace(/<br\s*\/?>/gi, '\n')) {
    if (ch === '{') depth++;
    if (ch === '}') depth--;
    if (depth === 0 && /[,，、;；\n]/.test(ch)) { out.push(cur); cur = ''; } else cur += ch;
  }
  out.push(cur);
  return out;
}

function globToRegex(glob) {
  let re = '', depth = 0;
  for (let i = 0; i < glob.length; i++) {
    const c = glob[i];
    if (c === '*') {
      if (glob[i + 1] === '*') {
        if (glob[i + 2] === '/') { re += '(?:.*/)?'; i += 2; } else { re += '.*'; i += 1; }
      } else re += '[^/]*';
    } else if (c === '?') re += '[^/]';
    else if (c === '{') { re += '(?:'; depth++; }
    else if (c === '}' && depth) { re += ')'; depth--; }
    else if (c === ',' && depth) re += '|';
    else re += c.replace(/[.+^$()|[\]\\{}]/g, '\\$&');
  }
  return new RegExp(`^${re}$`, 'i');
}

function tableRows(markdown) {
  return markdown.split(/\r?\n/).map((l) => l.trim())
    .filter((l) => l.startsWith('|') && !/^\|[\s:|-]+$/.test(l))
    .map((l) => l.replace(/^\|/, '').replace(/\|$/, '').split(/(?<!\\)\|/).map((c) => c.trim()));
}

function checkProvenance() {
  const doc = path.join(ROOT, 'PROVENANCE.md');
  if (!exists(doc)) return result('fail', '缺少 PROVENANCE.md', { failures: ['缺少 PROVENANCE.md'] });
  const patterns = [];
  for (const row of tableRows(read(doc))) {
    for (const cell of row) {
      for (let token of splitCell(cell)) {
        token = token.trim().replaceAll('\\', '/').replace(/^\.\//, '');
        if (!token.includes('Assets/') || /\s\|/.test(token)) continue;
        if (token.endsWith('/')) token += '**';
        patterns.push(globToRegex(token));
      }
    }
  }
  const failures = [];
  let total = 0, covered = 0;
  for (const project of ['starter', 'reference']) {
    const assets = path.join(ROOT, project, 'Assets');
    if (!exists(assets)) { failures.push(`缺少 ${project}/Assets`); continue; }
    for (const file of walk(assets)) {
      if (file.endsWith('.meta')) continue;
      const inProject = path.relative(path.join(ROOT, project), file).replaceAll('\\', '/');
      if (inProject.startsWith('Assets/VerifierTests/')) continue;
      total++;
      if (patterns.some((re) => re.test(inProject) || re.test(`${project}/${inProject}`))) covered++;
      else failures.push(`未登记来源：${project}/${inProject}`);
    }
  }
  return result(failures.length ? 'fail' : 'pass', `Assets 文件 ${covered}/${total} 已登记`,
    { failures, counts: { total, passed: covered, failed: total - covered } });
}

// ---------- trace ----------

function collectTestNames() {
  const names = new Set();
  const dir = path.join(ROOT, 'verifier', 'UnityTests');
  if (!exists(dir)) return names;
  for (const file of walk(dir).filter((f) => f.endsWith('.cs'))) {
    let cls = '', pending = false;
    for (const line of read(file).split(/\r?\n/)) {
      const c = line.match(/\bclass\s+(\w+)/);
      if (c) cls = c[1];
      const t = line.trim();
      if (/^\[(Test|UnityTest|TestCase|TestCaseSource)\b/.test(t)) pending = true;
      const tn = t.match(/TestName\s*=\s*"([^"]+)"/);
      if (tn) names.add(tn[1]);
      if (!pending) continue;
      const m = t.match(/\bpublic\s+(?:static\s+)?[\w<>[\]]+\s+(\w+)\s*\(/);
      if (m) { names.add(m[1]); names.add(`${cls}.${m[1]}`); pending = false; }
    }
  }
  const replays = path.join(ROOT, 'verifier', 'replays');
  if (exists(replays)) for (const f of fs.readdirSync(replays)) if (f.endsWith('.json')) names.add(f.slice(0, -5));
  return names;
}

function collectRubricItems() {
  const file = path.join(ROOT, 'agent-playtest', 'RUBRIC.md');
  const items = new Set();
  if (!exists(file)) return items;
  for (const row of tableRows(read(file))) {
    const m = row[0].replaceAll('`', '').match(/^RB-[\w.-]+$/);
    if (m) items.add(m[0]);
  }
  return items;
}

function checkTrace() {
  const reqFile = path.join(ROOT, 'REQUIREMENTS.md');
  const accFile = path.join(ROOT, 'ACCEPTANCE.md');
  for (const f of [reqFile, accFile]) if (!exists(f)) return result('fail', `缺少 ${rel(f)}`, { failures: [`缺少 ${rel(f)}`] });
  const required = [...new Set(read(reqFile).match(/R\d+\.\d+/g) ?? [])];
  const tests = collectTestNames(), rubric = collectRubricItems();
  const rows = new Map();
  const failures = [];
  for (const row of tableRows(read(accFile))) {
    const id = row[0]?.replaceAll('`', '').replaceAll('*', '').trim();
    if (!/^R\d+\.\d+$/.test(id ?? '')) continue;
    if (!required.includes(id)) failures.push(`${id}：REQUIREMENTS.md 中没有这个编号`);
    const threshold = row[1] ?? '', refs = [...(row[2] ?? '').matchAll(/`([^`]+)`/g)].map((m) => m[1]);
    if (!threshold || /^(-|—|无|待定|TBD)$/i.test(threshold)) failures.push(`${id}：没有达标标准`);
    let real = 0;
    for (const ref of refs) {
      if (tests.has(ref) || rubric.has(ref)) real++;
      else if (!(ref.startsWith('check:') && ORDER.includes(ref.slice(6)))) failures.push(`${id}：找不到测试或评分项 ${ref}`);
    }
    if (!real) failures.push(`${id}：没有指向任何现有测试名或 rubric 条目`);
    rows.set(id, true);
  }
  for (const id of required) if (!rows.has(id)) failures.push(`${id}：ACCEPTANCE.md 中缺失`);
  const bad = new Set(failures.map((f) => f.split('：')[0])).size;
  return result(failures.length ? 'fail' : 'pass', `需求编号 ${required.length - required.filter((r) => failures.some((f) => f.startsWith(r + '：'))).length}/${required.length} 可追溯`,
    { failures, counts: { total: required.length, passed: Math.max(0, required.length - bad), failed: bad } });
}

// ---------- edit / play ----------

const decode = (s) => s.replaceAll('&lt;', '<').replaceAll('&gt;', '>').replaceAll('&quot;', '"').replaceAll('&apos;', "'")
  .replace(/&#x([0-9a-f]+);/gi, (_, h) => String.fromCodePoint(parseInt(h, 16))).replace(/&#(\d+);/g, (_, d) => String.fromCodePoint(+d)).replaceAll('&amp;', '&');

function parseResults(xml) {
  if (!xml.includes('</test-run>')) throw new InfraError('测试结果 XML 不完整（Unity 可能中途崩溃）');
  const run = xml.match(/<test-run\b[^>]*>/)?.[0] ?? '';
  const runResult = run.match(/\bresult="([^"]*)"/)?.[1] ?? '';
  const cases = [];
  for (const m of xml.matchAll(/<test-case\b([^>]*?)(?:\/>|>([\s\S]*?)<\/test-case>)/g)) {
    const attr = (n) => decode(m[1].match(new RegExp(`\\s${n}="([^"]*)"`))?.[1] ?? '');
    const body = m[2] ?? '';
    const msg = body.match(/<message>\s*(?:<!\[CDATA\[([\s\S]*?)\]\]>|([\s\S]*?))\s*<\/message>/);
    cases.push({ name: attr('fullname') || attr('name'), result: attr('result'), message: msg ? (msg[1] ?? decode(msg[2])).trim() : '' });
  }
  return { cases, runResult };
}

async function checkTests(mode, target) {
  const platform = mode === 'edit' ? 'EditMode' : 'PlayMode';
  const unity = findUnity();
  requireProject(target);
  const source = path.join(ROOT, 'verifier', 'UnityTests', platform);
  if (!exists(source)) throw new InfraError(`缺少 ${rel(source)}`);

  const outDir = path.join(ROOT, 'build', path.basename(target), 'test-results');
  fs.mkdirSync(outDir, { recursive: true });
  const xmlFile = path.join(outDir, `${mode}.xml`), logFile = path.join(outDir, `${mode}.log`);
  removeBuildOutput(xmlFile);
  removeBuildOutput(logFile);

  const assets = path.join(target, 'Assets');
  const dest = path.join(assets, 'VerifierTests');
  if (exists(dest) && !exists(path.join(dest, MARKER))) {
    throw new InfraError(`${rel(dest)} 已存在且不是本脚本创建的，为避免覆盖，请先移走`);
  }
  const initScenes = () => fs.readdirSync(assets).filter((f) => /^InitTestScene.*\.unity(\.meta)?$/.test(f));
  const initBefore = new Set(initScenes());
  const cleanup = () => {
    fs.rmSync(dest, { recursive: true, force: true, maxRetries: 10, retryDelay: 500 });
    fs.rmSync(`${dest}.meta`, { force: true });
    for (const f of initScenes()) if (!initBefore.has(f)) fs.rmSync(path.join(assets, f), { force: true });
  };

  let proc;
  cleanups.add(cleanup);
  try {
    cleanup();
    fs.mkdirSync(dest);
    fs.writeFileSync(path.join(dest, MARKER), '');
    fs.cpSync(source, path.join(dest, platform), { recursive: true });
    // 固定编辑器平台，避免上一次 WebGL 打包改变测试环境。
    const args = ['-batchmode', ...(mode === 'edit' ? ['-nographics'] : []), '-projectPath', target, '-buildTarget', 'Win64',
      '-runTests', '-testPlatform', platform, '-assemblyNames', `AlleyDock.Verifier.${platform}`,
      '-testResults', xmlFile, '-logFile', logFile];
    proc = await run(unity, args, {
      timeoutMs: 45 * 60_000,
      env: { ...process.env, ALLEYDOCK_VERIFIER_REPLAYS: path.join(ROOT, 'verifier', 'replays') },
    });
  } finally {
    cleanup();
    cleanups.delete(cleanup);
  }

  const where = `日志：${rel(logFile)}`;
  if (proc.spawnError) throw new InfraError(`无法启动 Unity：${proc.spawnError.message}`);
  if (proc.timedOut) throw new InfraError(`Unity 运行超时，已结束本脚本启动的进程。${where}`);
  const diag = diagnoseLog(logFile);
  if (!exists(xmlFile)) {
    return result('error', `${diag?.kind ?? '没有生成测试结果 XML'}（Unity 退出码 ${proc.code}）。${where}`, { failures: diag?.lines ?? [] });
  }
  const { cases, runResult } = parseResults(read(xmlFile));
  const counts = { total: cases.length, passed: 0, failed: 0, inconclusive: 0, skipped: 0 };
  for (const c of cases) counts[{ Passed: 'passed', Failed: 'failed', Inconclusive: 'inconclusive' }[c.result] ?? 'skipped']++;
  const failures = cases.filter((c) => c.result !== 'Passed')
    .map((c) => `[${{ Failed: '失败', Inconclusive: '未判定', Skipped: '跳过' }[c.result] ?? c.result}] ${c.name}：${c.message.split(/\r?\n/).map((s) => s.trim()).filter(Boolean).slice(0, 4).join(' | ')}`);
  const summary = `共 ${counts.total}，通过 ${counts.passed}，失败 ${counts.failed}，未判定 ${counts.inconclusive}，跳过 ${counts.skipped}`;

  if (diag?.kind === 'Unity 崩溃' || ![0, 2].includes(proc.code)) {
    return result('error', `${diag?.kind ?? 'Unity 异常退出'}（退出码 ${proc.code}）；${summary}。${where}`, { failures, counts });
  }
  if (cases.length === 0) return result('error', `没有发现任何验收测试。${where}`, { counts });
  if (counts.failed === 0 && (proc.code === 2 && counts.inconclusive + counts.skipped === 0 || runResult.startsWith('Failed'))) {
    return result('error', `Unity 报告运行失败但没有失败用例；${summary}。${where}`, { failures, counts });
  }
  const status = counts.failed ? 'fail' : counts.inconclusive + counts.skipped ? 'incomplete' : 'pass';
  return result(status, `${summary}。结果：${rel(xmlFile)}`, { failures, counts });
}

// ---------- build ----------

async function checkBuild(target) {
  const unity = findUnity();
  requireProject(target);
  const base = path.join(ROOT, 'build', path.basename(target));
  fs.mkdirSync(base, { recursive: true });
  const platforms = [
    { name: 'Windows', dir: 'win', buildTarget: 'Win64', method: 'AlleyDock.EditorTools.Builder.BuildWindows', output: 'AlleyDock.exe' },
    { name: 'WebGL', dir: 'web', buildTarget: 'WebGL', method: 'AlleyDock.EditorTools.Builder.BuildWebGL', output: 'index.html' },
  ];
  const failures = [];
  let passed = 0, infra = false;
  for (const p of platforms) {
    const outDir = path.join(base, p.dir), logFile = path.join(base, `build-${p.dir}.log`);
    removeBuildOutput(outDir);
    removeBuildOutput(logFile);
    fs.mkdirSync(outDir, { recursive: true });
    console.log(`  正在打包 ${p.name}……（日志 ${rel(logFile)}）`);
    const proc = await run(unity, ['-batchmode', '-quit', '-projectPath', target, '-buildTarget', p.buildTarget, '-executeMethod', p.method, '-logFile', logFile],
      { timeoutMs: 90 * 60_000, env: { ...process.env, ALLEYDOCK_BUILD_DIR: outDir } });
    const log = exists(logFile) ? read(logFile) : '';
    const diag = diagnoseLog(logFile);
    const problems = [];
    if (proc.spawnError) problems.push(`无法启动 Unity：${proc.spawnError.message}`);
    if (proc.timedOut) problems.push('超时');
    if (proc.code !== 0) problems.push(`Unity 退出码 ${proc.code}`);
    if (!log.includes('Build succeeded:')) problems.push('日志中没有 "Build succeeded:"');
    if (!exists(path.join(outDir, p.output))) problems.push(`输出目录缺少 ${p.output}`);
    if (problems.length) {
      if (proc.spawnError || proc.timedOut || diag) infra = true;
      failures.push(`${p.name}：${[diag?.kind, ...problems].filter(Boolean).join('；')}`, ...(diag?.lines ?? []));
    } else passed++;
  }
  return result(infra ? 'error' : passed === platforms.length ? 'pass' : 'fail', `打包成功 ${passed}/${platforms.length}，输出 ${rel(base)}`,
    { failures, counts: { total: platforms.length, passed, failed: platforms.length - passed } });
}

// ---------- demo ----------

const SHOTS = ['1-title.png', '2-district1.png', '3-district2.png', '4-boss.png', '5-result.png'];

async function checkDemo(target) {
  const base = path.join(ROOT, 'build', path.basename(target));
  const exe = path.join(base, 'win', 'AlleyDock.exe');
  if (!exists(exe)) throw new InfraError(`找不到 ${rel(exe)}，请先运行 --only build`);
  const outDir = path.join(base, 'demo'), logFile = path.join(base, 'demo.log');
  removeBuildOutput(outDir);
  removeBuildOutput(logFile);
  fs.mkdirSync(outDir, { recursive: true });
  const proc = await run(exe, ['-demo', outDir, '-logFile', logFile, '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720'],
    { timeoutMs: 180_000 });
  if (proc.spawnError) throw new InfraError(`无法启动游戏：${proc.spawnError.message}`);

  const checks = [];
  const check = (ok, text) => checks.push({ ok: !!ok, text });
  check(!proc.timedOut, `3 分钟内结束（实际 ${proc.seconds.toFixed(0)} 秒${proc.timedOut ? '，超时已结束进程' : ''}）`);
  check(proc.code === 0, `胜利退出码为 0（实际 ${proc.code}）`);

  const hashes = new Map();
  for (const name of SHOTS) {
    const file = path.join(outDir, name);
    if (!exists(file)) { check(false, `截图 ${name} 存在`); continue; }
    const data = fs.readFileSync(file);
    const png = data.length > 1024 && data.subarray(0, 8).equals(Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]));
    check(png, `截图 ${name} 是有效 PNG${png ? `（${data.readUInt32BE(16)}×${data.readUInt32BE(20)}）` : ''}`);
    const hash = createHash('sha256').update(data).digest('hex');
    check(!hashes.has(hash), `截图 ${name} 与其他截图内容不同`);
    hashes.set(hash, name);
  }

  let data = null;
  try {
    data = JSON.parse(read(path.join(outDir, 'result.json')));
  } catch (e) {
    check(false, `result.json 可读取（${e.code ?? e.message}）`);
  }
  if (data) {
    const int = (v, min, max = Number.MAX_SAFE_INTEGER) => Number.isInteger(v) && v >= min && v <= max;
    check(typeof data.outcome === 'string' && data.outcome && !/defeat|fail|lose|失败/i.test(data.outcome), `outcome 表示胜利（${JSON.stringify(data.outcome)}）`);
    check(int(data.hp, 1, 100), `hp 在 1–100（${data.hp}）`);
    check(int(data.totalSteps, 1), `totalSteps 为正整数（${data.totalSteps}）`);
    const d = Array.isArray(data.districts) ? data.districts : [];
    check(d.length === 3 && d.every((x, i) => x?.index === i + 1), 'districts 依次为 1、2、3 段');
    check(d.length === 3 && d.every((x) => int(x?.steps, 1) && int(x?.hpAtEnd, 1, 100)), 'districts 的 steps 与 hpAtEnd 合法');
    check(d.length === 3 && d.reduce((s, x) => s + (x?.steps ?? 0), 0) <= data.totalSteps, '各段步数之和不超过 totalSteps');
    check(d.length === 3 && d[2]?.hpAtEnd === data.hp, '第三段结束生命等于最终 hp');
  }

  const passed = checks.filter((c) => c.ok).length;
  const failures = checks.filter((c) => !c.ok).map((c) => `未满足：${c.text}`);
  const diag = diagnoseLog(logFile);
  const crashed = diag?.kind === 'Unity 崩溃' || (proc.code !== null && (proc.code < 0 || proc.code >= 0x80000000));
  return result(crashed ? 'error' : failures.length ? 'fail' : 'pass',
    `${crashed ? '游戏崩溃；' : ''}检查项 ${passed}/${checks.length}，输出 ${rel(outDir)}`,
    { failures, counts: { total: checks.length, passed, failed: checks.length - passed } });
}

// ---------- 入口 ----------

function usage(message) {
  console.error(`${message}\n用法：node scripts/check.mjs [--only ${ORDER.join('|')}] [--target reference|starter|<路径>] [--report <文件>]`);
  process.exit(3);
}

function parseArgs(argv) {
  const opts = { only: null, target: 'reference', report: null };
  for (let i = 0; i < argv.length; i += 2) {
    const key = argv[i]?.replace(/^--/, ''), value = argv[i + 1];
    if (!argv[i].startsWith('--') || !(key in opts)) usage(`未知参数：${argv[i]}`);
    if (value === undefined || value.startsWith('--')) usage(`参数 ${argv[i]} 缺少取值`);
    opts[key] = value;
  }
  if (opts.only && !ORDER.includes(opts.only)) usage(`未知检查项：${opts.only}`);
  return opts;
}

async function main() {
  const opts = parseArgs(process.argv.slice(2));
  const target = ['reference', 'starter'].includes(opts.target) ? path.join(ROOT, opts.target) : path.resolve(opts.target);
  const names = opts.only ? [opts.only] : ORDER;
  const checks = [];
  console.log(`《雨巷码头》验收 | 目标：${rel(target)} | 检查：${names.join(', ')}`);
  for (const name of names) {
    console.log(`\n== ${name} ==`);
    const started = Date.now();
    let r;
    try {
      if (name === 'structure') r = checkStructure();
      else if (name === 'provenance') r = checkProvenance();
      else if (name === 'trace') r = checkTrace();
      else if (name === 'build') r = await checkBuild(target);
      else if (name === 'demo') r = await checkDemo(target);
      else r = await checkTests(name, target);
    } catch (e) {
      r = result('error', e instanceof InfraError ? e.message : `脚本异常：${e.stack ?? e}`);
    }
    r = { name, ...r, seconds: Math.round((Date.now() - started) / 100) / 10 };
    checks.push(r);
    console.log(`[${STATUS_TEXT[r.status]}] ${r.message}`);
    for (const f of r.failures.slice(0, 60)) console.log(`  - ${f}`);
    if (r.failures.length > 60) console.log(`  - ……另有 ${r.failures.length - 60} 条，见 --report`);
  }

  const count = (s) => checks.filter((c) => c.status === s).length;
  const exitCode = count('error') ? 2 : count('fail') + count('incomplete') ? 1 : 0;
  console.log(`\n总计 ${checks.length} 项检查：通过 ${count('pass')}，未通过 ${count('fail')}，未能判定 ${count('incomplete')}，运行错误 ${count('error')}`);
  console.log(exitCode === 0 ? '结论：通过' : exitCode === 1 ? '结论：未通过' : '结论：运行错误，未能完成验收');

  if (opts.report) {
    const file = path.resolve(opts.report);
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, JSON.stringify({ time: new Date().toISOString(), target: rel(target), exitCode, checks }, null, 2) + '\n');
    console.log(`报告：${rel(file)}`);
  }
  process.exitCode = exitCode;
}

await main();
