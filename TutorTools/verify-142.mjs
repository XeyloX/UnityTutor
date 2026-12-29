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
assert.equal(createHash('sha256').update(archive).digest('hex'), '320780e9450904af81c11c7b9f9ea8717f06cfa933fa891e03130e023ff61bf6');
assert.ok(archive.equals(read('../Library/UnityTutor/')), 'Rebuild differs from v1.42.0');
for (const suite of ['adaptive-teaching','evidence-integrity','project-intelligence','source-index','teaching-guidance'])
    run('test-' + suite + '-offline.mjs');
