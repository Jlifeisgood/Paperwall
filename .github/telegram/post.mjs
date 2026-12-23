// Сообщение о новой версии в Telegram-канал. Запускает .github/workflows/telegram.yml после успешной сборки релиза.
// Текст: channel.ru.md в теге, если в его заголовке стоит эта версия; иначе короткое сообщение со ссылкой.
// Проверка без отправки: node .github/telegram/post.mjs v0.4.0 --dry
import { execFileSync } from 'node:child_process';

const REPO = 'Jlifeisgood/Paperwall', CHANNEL = 'paperwall_app';
const tag = process.argv[2] ?? '', dry = process.argv.includes('--dry');
if (!/^v\d+\.\d+\.\d+$/.test(tag)) { console.log(`Не обычная версия (${tag}), пост не нужен.`); process.exit(0); }
const version = tag.slice(1), link = `https://github.com/${REPO}/releases/tag/${tag}`;

const show = (path, opt = {}) => { try { return execFileSync('git', ['show', `${tag}:${path}`], { stdio: ['ignore', 'pipe', 'ignore'], maxBuffer: 2e7, ...opt }); } catch { return null; } };
const html = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/\*\*(.+?)\*\*/g, '<b>$1</b>');

export function compose(src) {
  let photo = null, body = null;
  const m = src?.replace(/^\uFEFF/, '').replace(/\r/g, '').match(/^# *v?(\d+\.\d+\.\d+)[^\n]*\n([\s\S]*)$/);
  if (m && m[1] === version) {
    body = m[2].replace(/<!--[\s\S]*?-->/g, '').replace(/^!\[[^\]]*\]\(([^)\s]+)\)\s*$/m, (_, p) => { photo = p; return ''; }).replace(/\n{3,}/g, '\n\n').trim();
  }
  if (!body) { photo = null; body = `**Вышла Paperwall ${version}**\n\nЧто нового и файлы для скачивания по ссылке ниже.`; }
  return { photo, plain: `${body}\n\n${link}`, text: html(`${body}\n\nСкачать: ${link}`) };
}

const post = compose(show('channel.ru.md', { encoding: 'utf8' }));
const limit = post.photo ? 1024 : 4096;
if (post.text.replace(/<[^>]+>/g, '').length > limit) throw new Error(`Текст длиннее ${limit} знаков, сократите channel.ru.md`);
const image = post.photo ? show(post.photo) : null;
if (post.photo && !image) throw new Error(`В теге ${tag} нет картинки ${post.photo}`);
console.log(`${post.photo ? `[картинка ${post.photo}, ${image.length} байт]\n` : ''}${post.text}\n`);

const rel = await fetch(`https://api.github.com/repos/${REPO}/releases/tags/${tag}`, { headers: process.env.GITHUB_TOKEN ? { authorization: `Bearer ${process.env.GITHUB_TOKEN}` } : {} });
if (!rel.ok) throw new Error(`Релиз ${tag} не найден: HTTP ${rel.status}`);
const page = await fetch(`https://t.me/s/${CHANNEL}`);
if (!page.ok) throw new Error(`Канал не открылся: HTTP ${page.status}`);
if ((await page.text()).includes(`/releases/tag/${tag}"`)) { console.log('Об этой версии уже писали, пропускаю.'); process.exit(0); }
if (dry) { console.log('Проверка: ничего не отправлено.'); process.exit(0); }

const token = process.env.TELEGRAM_BOT_TOKEN;
if (!token) throw new Error('Нет секрета TELEGRAM_BOT_TOKEN');
const form = new FormData();
form.set('chat_id', `@${CHANNEL}`); form.set('parse_mode', 'HTML');
if (image) { form.set('caption', post.text); form.set('photo', new Blob([image]), post.photo.split('/').pop()); } else form.set('text', post.text);
let res;
try { res = await fetch(`https://api.telegram.org/bot${token}/${image ? 'sendPhoto' : 'sendMessage'}`, { method: 'POST', body: form }); }
catch { throw new Error('Telegram недоступен'); }   // без подробностей: в адресе запроса токен
const out = await res.json().catch(() => ({}));
if (!out.ok) throw new Error(`Telegram отказал: ${out.error_code ?? res.status} ${out.description ?? ''}`);
console.log(`Опубликовано: https://t.me/${CHANNEL}/${out.result.message_id}`);
