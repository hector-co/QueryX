import { readFileSync } from 'node:fs';

const harnesses = new Set(['github-copilot', 'codex', 'claude', 'opencode']);
const isComplexity = (value) => /^C[1-5]$/.test(value);
const isRecord = (value) => value !== null && typeof value === 'object' && !Array.isArray(value);

function readProfile(file) {
  try {
    const profile = JSON.parse(readFileSync(file, 'utf8'));
    if (!isRecord(profile)) throw new Error('expected a JSON object');

    for (const [harness, mappings] of Object.entries(profile)) {
      if (!harnesses.has(harness) || !isRecord(mappings)) {
        throw new Error('expected objects keyed by supported harness IDs');
      }
      for (const [complexity, model] of Object.entries(mappings)) {
        if (!isComplexity(complexity) || typeof model !== 'string' || !model.trim() || model !== model.trim()) {
          throw new Error('expected C1-C5 keys with nonempty, trimmed model IDs');
        }
      }
    }
    return profile;
  } catch (error) {
    if (error.code === 'ENOENT') return {};
    const reason = error instanceof SyntaxError ? 'invalid JSON' : error.message;
    throw new Error(`${file}: ${reason}`);
  }
}

try {
  const [harness, complexity, ...extra] = process.argv.slice(2);
  if (!harnesses.has(harness) || !isComplexity(complexity) || extra.length) {
    throw new Error('Usage: model-profile.mjs <github-copilot|codex|claude|opencode> <C1-C5>');
  }

  const local = readProfile('openspec/model-profiles.local.json')[harness]?.[complexity];
  const shared = readProfile('openspec/model-profiles.json')[harness]?.[complexity];
  const model = local ?? shared ?? null;
  const source = local ? 'local' : shared ? 'shared' : 'inherit';
  console.log(JSON.stringify({ model, source }));
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}