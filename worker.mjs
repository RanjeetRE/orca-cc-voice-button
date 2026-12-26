// CC Voice Button: keeps the small Windows program in app/ running while Orca is open.
// The program is not shipped as an .exe: on first start it is built from app/*.cs, on this PC,
// with the C# compiler that is part of Windows. What you can read here is what runs.
import { execFile, spawn } from 'node:child_process'
import { createHash } from 'node:crypto'
import { appendFileSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync } from 'node:fs'
import { delimiter, dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const HERE = dirname(fileURLToPath(import.meta.url))
const APP = join(HERE, 'app')
const DATA = join(process.env.LOCALAPPDATA || '', 'cc-voice-button')
const NET = join(process.env.SystemRoot || 'C:\\Windows', 'Microsoft.NET', 'Framework64', 'v4.0.30319')
const LIBS = ['PresentationFramework', 'PresentationCore', 'WindowsBase', 'UIAutomationClient', 'UIAutomationTypes', 'System.Xaml', 'System.Web.Extensions', 'System.Drawing', 'Accessibility']

let host = null
let child = null
let closing = false
let starts = []

function log(m) {
  try { appendFileSync(join(DATA, 'plugin.log'), `${new Date().toISOString()} ${m}\n`) } catch {}
}
// The button lives in the message box. The status bar item only appears when something needs you.
function notice(text, tooltip) {
  const p = text ? { id: 'voice', text, tone: 'warning', tooltip, visible: true } : { id: 'voice', visible: false }
  return host.call('statusBar.update', p).catch(() => {})
}
function fail(text, tooltip) {
  log(`${text}: ${tooltip}`)
  notice(text, tooltip)
}

function findClaude() {
  const dirs = [join(process.env.USERPROFILE || '', '.local', 'bin'), ...(process.env.PATH || process.env.Path || '').split(delimiter), join(process.env.APPDATA || '', 'npm')]
  for (const name of ['claude.exe', 'claude.cmd']) for (const d of dirs) if (d && existsSync(join(d, name))) return join(d, name)
  return null
}

function build() {
  const files = readdirSync(APP).filter((f) => f.endsWith('.cs')).sort()
  const hash = createHash('sha256')
  for (const f of [...files, 'app.manifest']) hash.update(readFileSync(join(APP, f)))
  const bin = join(DATA, 'bin')
  const name = `CCVoiceButton-${hash.digest('hex').slice(0, 12)}.exe`
  const exe = join(bin, name)
  mkdirSync(bin, { recursive: true })
  for (const f of readdirSync(bin)) if (f !== name) try { rmSync(join(bin, f)) } catch {} // still running: next time
  if (existsSync(exe)) return Promise.resolve(exe)
  const args = ['/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', `/win32manifest:${join(APP, 'app.manifest')}`, `/out:${exe}`, `/lib:${join(NET, 'WPF')}`, `/r:${LIBS.map((l) => l + '.dll').join(',')}`, ...files.map((f) => join(APP, f))]
  return new Promise((resolve, reject) => execFile(join(NET, 'csc.exe'), args, { windowsHide: true, timeout: 60000 }, (err, out) => (err || !existsSync(exe) ? reject(new Error(String(out || err?.message).trim().slice(0, 400))) : resolve(exe))))
}

async function start() {
  if (closing || child) return
  starts = starts.filter((t) => Date.now() - t < 600000)
  if (starts.length >= 5) return fail('Voice: stopped', 'It ended 5 times in 10 minutes. Click to try again. Details: %LOCALAPPDATA%\\cc-voice-button')
  starts.push(Date.now())
  const claude = findClaude()
  if (!claude) return fail('Voice: no Claude Code', 'Install Claude Code and sign in, then click here.')
  let exe
  try { exe = await build() } catch (e) { return fail('Voice: not built', e.message.slice(0, 240)) }
  if (closing || child) return
  const c = spawn(exe, ['--stdin', '--data', DATA, '--claude', claude], { stdio: ['pipe', 'ignore', 'ignore'] })
  child = c
  notice(null)
  c.stdin.on('error', () => {})
  c.on('error', (e) => { if (child === c) child = null; fail('Voice: not started', e.message.slice(0, 240)) })
  c.on('exit', (code) => { log(`ended (${code})`); if (child === c) child = null; if (!closing) setTimeout(start, 3000) })
}

const send = (line, answer) => () => {
  if (process.platform !== 'win32') return 'CC Voice Button works on Windows only.'
  if (!child) { starts = []; start(); return 'Starting, try again in a few seconds.' }
  child.stdin.write(line + '\n')
  return answer
}

export default function activate(orca) {
  host = orca.host
  orca.commands.register('voice.toggle', send('toggle', 'CC Voice Button'))
  orca.commands.register('voice.cancel', send('cancel', 'Cancelled.'))
  if (process.platform !== 'win32') { notice('Voice: Windows only', 'CC Voice Button works on Windows only.'); return {} }
  mkdirSync(DATA, { recursive: true })
  notice(null)
  start()
  return { dispose() { closing = true; try { child?.stdin.end('quit\n') } catch {} } }
}
