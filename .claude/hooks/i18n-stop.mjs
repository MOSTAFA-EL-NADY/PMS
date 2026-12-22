// Claude Code `Stop` hook: runs the translation check when Claude finishes a turn and hands a
// failure back to it. Registered in .claude/settings.json, which skips it on GitHub Actions so the
// @claude workflow never runs a pull request's copy of the check next to its token.
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

/** Exit code that stops Claude from finishing and shows it what this script wrote to stderr. */
const SEND_BACK_TO_CLAUDE = 2;

let input = {};
try {
  input = JSON.parse(readFileSync(0, 'utf8'));
} catch {
  // No hook input (run by hand): just check.
}

// Claude is already continuing because of this hook: let it finish rather than loop.
if (input.stop_hook_active) process.exit(0);

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const checkScript = join(root, 'src', 'Frontend', 'scripts', 'check-i18n.mjs');
const result = spawnSync(process.execPath, [checkScript], { encoding: 'utf8' });

if (result.status === 0) process.exit(0);

process.stderr.write(
  `${result.stderr}\nFix this only if work the user approved caused it; otherwise tell the user and change nothing.\n`,
);
process.exit(SEND_BACK_TO_CLAUDE);
