// The shared-folder guard: the assistant may only read inside TRAVELPROMO_FOLDERS.
//   npm test   (builds, then runs these with node's test runner)
import assert from 'node:assert/strict';
import { mkdir, mkdtemp, rm, symlink, writeFile } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { after, before, test } from 'node:test';
import { isInside, LocalFolders, parseFolders, UserError } from '../dist/files.js';

let base;
let shared;
let outside;

before(async () => {
  base = await mkdtemp(path.join(os.tmpdir(), 'tp-connector-'));
  shared = path.join(base, 'shared');
  outside = path.join(base, 'outside');
  await mkdir(path.join(shared, 'hunza'), { recursive: true });
  await mkdir(outside, { recursive: true });
  await writeFile(path.join(shared, 'hunza', 'lake.jpg'), 'x');
  await writeFile(path.join(shared, 'notes.txt'), 'x');
  await writeFile(path.join(outside, 'secret.jpg'), 'x');
  try {
    await symlink(path.join(outside, 'secret.jpg'), path.join(shared, 'link.jpg'));
    await symlink(outside, path.join(shared, 'linked-dir'), 'dir');
  } catch {
    // Windows without symlink rights: the link tests are skipped below.
  }
});

after(async () => rm(base, { recursive: true, force: true }));

test('isInside: the folder itself and below, never a sibling with the same prefix', () => {
  const root = path.resolve('/data/shared');
  assert.equal(isInside(root, root), true);
  assert.equal(isInside(path.join(root, 'a', 'b.jpg'), root), true);
  assert.equal(isInside(path.resolve('/data/shared-other/b.jpg'), root), false);
  assert.equal(isInside(path.resolve('/data/b.jpg'), root), false);
});

test('parseFolders: separators, quotes, home folder', () => {
  const parsed = parseFolders(`"${path.join(os.homedir(), 'a')}";~/b\n`);
  assert.deepEqual(parsed, [path.join(os.homedir(), 'a'), path.join(os.homedir(), 'b')]);
  assert.deepEqual(parseFolders(''), []);
  assert.deepEqual(parseFolders(undefined), []);
});

test('resolve: files inside, relative paths, and refusals', async () => {
  const folders = await LocalFolders.open([shared, path.join(base, 'missing')]);
  assert.deepEqual(folders.missing, [path.join(base, 'missing')]);
  assert.match(await folders.resolve(path.join(shared, 'hunza', 'lake.jpg')), /lake\.jpg$/);
  assert.match(await folders.resolve('hunza/lake.jpg'), /lake\.jpg$/);
  await assert.rejects(folders.resolve(path.join(outside, 'secret.jpg')), UserError);
  await assert.rejects(folders.resolve(path.join(shared, '..', 'outside', 'secret.jpg')), UserError);
  await assert.rejects(folders.resolve('../outside/secret.jpg'), UserError);
  await assert.rejects(folders.resolve(path.join(shared, 'nope.jpg')), UserError);
});

test('symbolic links pointing outside are refused and not listed', async (t) => {
  const folders = await LocalFolders.open([shared]);
  const listing = await folders.list('', { recursive: true });
  const names = listing.files.map((f) => path.basename(f.path));
  assert.ok(names.includes('lake.jpg'));
  assert.ok(!names.includes('notes.txt'), 'only photos, videos and music are listed');
  assert.ok(!names.includes('secret.jpg'), 'files behind a link to an outside folder are not listed');
  try {
    await folders.resolve('link.jpg');
  } catch (error) {
    assert.ok(error instanceof UserError);
    return;
  }
  t.skip('no symlink rights on this computer');
});

test('nothing shared: a clear message', async () => {
  const folders = await LocalFolders.open([]);
  await assert.rejects(folders.resolve('x.jpg'), /No folders on this computer are shared/);
});
