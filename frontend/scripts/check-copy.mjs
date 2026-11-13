// Fails when user-visible text in the UI names internal tools or technical details (vendors we
// run on, API jargon, tokens…). Customers should only ever see plain product language.
//
//   node scripts/check-copy.mjs        (also runs as part of `npm run lint`)
//
// It checks string literals and JSX text in src/**/*.tsx; comments, imports and code identifiers
// are ignored. The AI model settings page may name AI providers: there they're the user's choice.
import { readdirSync, readFileSync, statSync } from 'node:fs';
import path from 'node:path';

const root = path.resolve(import.meta.dirname, '..', 'src');

/** Pattern + why. Case-sensitive where the lowercase form is ordinary code (urls, MIME types). */
const BANNED = [
  [/\b(gemini|omni|veo|pexels|pixabay|n8n|remotion|ffmpeg|ffprobe)\b/i, 'tool or vendor name'],
  [/\b(webhooks?|workflows?|pipeline|renderer|payload|endpoint|embeddings?)\b/i, 'internal mechanics'],
  [/\b(access tokens?|api keys?|tokens?|jwt|oauth|graph api|marketing api)\b/i, 'credential jargon'],
  [/\b(API|HTTP|JSON|UUID|GUID)\b/, 'technical acronym'],
  [/\bact_\d|\bEAAB/, 'raw Facebook identifier'],
];

/** Files allowed to name AI providers and models (the user picks them there). */
const ALLOW_PROVIDER_NAMES = new Set(['features/settings/components/ai-model-form.tsx']);

/**
 * Literal strings that are code, not copy: paths and imports, MIME types, and Tailwind class
 * lists (every token looks like a utility: has a dash, colon, bracket, slash or digit, or is a
 * known bare utility). Anything else — including short lowercase phrases — is checked.
 */
const BARE_UTILITIES = new Set(['flex', 'grid', 'block', 'inline', 'hidden', 'relative', 'absolute', 'fixed', 'sticky', 'truncate', 'underline', 'italic', 'uppercase', 'lowercase', 'capitalize', 'border', 'rounded', 'shadow', 'grow', 'shrink', 'contents', 'group', 'peer', 'container', 'sr-only', 'transition', 'resize', 'invisible', 'visible', 'static', 'isolate', 'outline', 'ring', 'blur']);
const looksLikeCode = (text) =>
  /^[@./~]/.test(text) ||
  /^[a-z]+\/[a-z0-9.+-]+(,\s*[a-z]+\/[a-z0-9.+-]+)*$/.test(text) ||
  text.split(/\s+/).every((t) => BARE_UTILITIES.has(t) || /^!?[a-z0-9]+([:/[\].#%-][\w:/[\]().#%,'-]*)+$/.test(t));

function* files(dir) {
  for (const name of readdirSync(dir)) {
    const full = path.join(dir, name);
    if (statSync(full).isDirectory()) yield* files(full);
    else if (full.endsWith('.tsx')) yield full;
  }
}

const stripComments = (source) =>
  source
    .replace(/\{\/\*[\s\S]*?\*\/\}/g, (m) => m.replace(/[^\n]/g, ' '))
    .replace(/\/\*[\s\S]*?\*\//g, (m) => m.replace(/[^\n]/g, ' '))
    .replace(/(^|[^:'"`])\/\/.*$/gm, (m, lead) => lead + ' '.repeat(m.length - lead.length));

/** String literals and JSX text runs, with their line numbers. */
function* copyIn(source) {
  // Module names are code: single-line imports, the `from '…'` of multi-line ones, dynamic imports.
  const code = stripComments(source)
    .replace(/^import .*$/gm, '')
    .replace(/\bfrom\s+(['"])[^'"\n]+\1/g, (m) => ' '.repeat(m.length))
    .replace(/\b(import|require)\s*\(\s*(['"])[^'"\n]+\2\s*\)/g, (m) => ' '.repeat(m.length));
  const lineOf = (index) => code.slice(0, index).split('\n').length;
  for (const m of code.matchAll(/'((?:[^'\\\n]|\\.)*)'|"((?:[^"\\\n]|\\.)*)"|`((?:[^`\\]|\\.)*)`/g)) {
    const text = (m[1] ?? m[2] ?? m[3] ?? '').replace(/\$\{[^}]*\}/g, ' ');
    if (text.trim() && !looksLikeCode(text.trim())) yield { line: lineOf(m.index), text };
  }
  for (const m of code.matchAll(/>([^<>{}]*[A-Za-z][^<>{}]*)</g)) {
    if (/=>|&&|\|\||\?\s|;\s*$/.test(m[1])) continue; // generics / expressions, not text
    yield { line: lineOf(m.index), text: m[1] };
  }
}

const problems = [];
for (const file of files(root)) {
  const rel = path.relative(root, file).split(path.sep).join('/');
  const source = readFileSync(file, 'utf8');
  for (const { line, text } of copyIn(source)) {
    for (const [pattern, why] of BANNED) {
      // That page is where the owner pastes their provider's "API key": the words they'll see at the provider.
      if (ALLOW_PROVIDER_NAMES.has(rel) && (why === 'tool or vendor name' || why === 'credential jargon' || why === 'technical acronym')) continue;
      const hit = text.match(pattern);
      if (hit) problems.push(`src/${rel}:${line}  "${hit[0]}" (${why}) in: ${text.trim().slice(0, 90)}`);
    }
  }
}

if (problems.length) {
  console.error(`User-facing text must not show technical details (${problems.length}):\n  ${problems.join('\n  ')}`);
  process.exit(1);
}
console.log('Copy check passed: no technical details in user-facing text.');
