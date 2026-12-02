const test = require('node:test');
const assert = require('node:assert/strict');
const { ALL_VIEW, THEMES, migrateData, normalizeAppearance, tasksForView, destinationCategory } = require('../src/next-core.js');

const fixture = () => ({
  version: 1, activeCat: 'work',
  categories: [
    { id: 'today', name: '今天', icon: '' },
    { id: 'work', name: '工作', icon: '' },
    { id: 'study', name: '科研', icon: '' },
  ],
  tasks: [
    { id: 'one', catId: 'work', title: '记录', done: false, notes: '保留备注', subtasks: [{ id: 'sub', text: '子任务', done: true }] },
    { id: 'two', catId: 'study', title: '完成项', done: true, date: '2026-12-03' },
  ],
});

test('upgrade removes empty Today and All includes every category and status', () => {
  const original = fixture();
  const migrated = migrateData(original);
  assert.deepEqual(migrated.tasks, original.tasks);
  assert.equal(original.categories.length, 3);
  assert.deepEqual(migrated.categories.map((c) => c.id), ['work', 'study']);
  assert.equal(migrated.activeCat, ALL_VIEW);
  assert.equal(tasksForView(migrated).length, 2);
  assert.deepEqual(tasksForView(migrated, 'study').map((t) => t.id), ['two']);
});

test('legacy Today tasks keep all content and receive an explicit Inbox', () => {
  const original = fixture();
  original.tasks[0].catId = 'today';
  const migrated = migrateData(original);
  const inbox = migrated.categories.find((c) => c.name === '未分类');
  assert(inbox);
  const task = migrated.tasks[0];
  assert.equal(task.catId, inbox.id);
  assert.deepEqual({ ...task, catId: 'today' }, original.tasks[0]);
  assert.equal(migrated.tasks.length, 2);
});

test('orphaned imported tasks stay accessible and migration is repeatable', () => {
  const original = fixture();
  original.tasks[0].catId = 'missing';
  const migrated = migrateData(original);
  assert(migrated.categories.some((c) => c.id === migrated.tasks[0].catId));
  migrated.activeCat = 'study';
  migrated.appearance = { theme: 'dark', transparency: 37 };
  assert.deepEqual(migrateData(migrated), migrated);
});

test('adding in All always assigns a real, selected category', () => {
  const data = migrateData(fixture());
  assert.equal(destinationCategory(data), 'work');
  data.addCat = 'study';
  assert.equal(destinationCategory(data), 'study');
  data.activeCat = 'work';
  assert.equal(destinationCategory(data), 'work');
  data.activeCat = ALL_VIEW;
  data.addCat = 'deleted';
  assert.equal(destinationCategory(data), 'work');
});

test('appearance survives JSON saving and invalid settings have usable defaults', () => {
  for (const theme of THEMES) {
    const data = migrateData(fixture());
    data.appearance = { theme: theme.id, transparency: 53 };
    const restored = migrateData(JSON.parse(JSON.stringify(data)));
    assert.deepEqual(restored.appearance, data.appearance);
  }
  assert.deepEqual(normalizeAppearance({ theme: 'missing', transparency: NaN }), { theme: 'light', transparency: 18 });
  assert.equal(normalizeAppearance({ theme: 'dark', transparency: 200 }).transparency, 80);
  assert.equal(normalizeAppearance({ theme: 'dark', transparency: -3 }).transparency, 0);
});
