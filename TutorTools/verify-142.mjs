import {execFileSync} from 'node:child_process';
import {readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
const root = fileURLToPath(new URL('../', import.meta.url));
const run = script => execFileSync(process.execPath, ['TutorTools/' + script], {cwd:root, stdio:'inherit'});
run('package.mjs');
const name = 'com.tutorstudy.editor-1.42.0.tgz';
const read = dir => readFileSync(new URL(dir + name, import.meta.url));
const archive = read('Releases/');
assert.equal(createHash('sha256').update(archive).digest('hex'), '20809e9ab05777a6048cc4a70d6ae5589daea63db9888330eba3cbb3273d4441');
assert.ok(archive.equals(read('../Library/UnityTutor/')), 'Rebuild differs from v1.42.0');
for (const suite of ['adaptive-teaching','evidence-integrity','project-intelligence','source-index','teaching-guidance'])
    run('test-' + suite + '-offline.mjs');
