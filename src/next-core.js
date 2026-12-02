/* Shared data rules; also loadable in Node for migration and regression checks. */
(function (root, factory) {
  const core = factory();
  if (typeof module === 'object' && module.exports) module.exports = core;
  else root.NextCore = core;
})(globalThis, function () {
  const ALL_VIEW = '__next_all__';
  const THEMES = Object.freeze([
    { id: 'light', label: '浅色', swatch: '#f1f4f5' },
    { id: 'dark', label: '深色', swatch: '#222c3b' },
    { id: 'forest', label: '松绿', swatch: '#c4ddca' },
    { id: 'ocean', label: '雾蓝', swatch: '#c4d8f0' },
    { id: 'lavender', label: '淡紫', swatch: '#d9c9eb' },
    { id: 'rose', label: '暖粉', swatch: '#ebc6d2' },
    { id: 'sand', label: '暖沙', swatch: '#e7d6b7' },
  ]);

  function normalizeAppearance(value) {
    const theme = THEMES.some((t) => t.id === value?.theme) ? value.theme : 'light';
    const raw = value?.transparency;
    const number = typeof raw === 'number' ? raw : NaN;
    return { theme, transparency: Number.isFinite(number) ? Math.round(Math.max(0, Math.min(80, number))) : 18 };
  }

  function migrateData(input) {
    const data = structuredClone(input);
    if (!Array.isArray(data.categories) || !Array.isArray(data.tasks)) throw new Error('Invalid Next data');
    const previousView = data.activeCat;
    if (!data.nextVersion) {
      const removedIds = new Set(data.categories.filter((c) => c.id === 'today' || c.name === '今天').map((c) => c.id));
      data.categories = data.categories.filter((c) => !removedIds.has(c.id));
      // A legacy Today task keeps its content and goes into an explicit Inbox.
      if (data.tasks.some((t) => removedIds.has(t.catId))) {
        let inbox = data.categories.find((c) => c.name === '未分类');
        if (!inbox) {
          let id = 'next-inbox';
          while (data.categories.some((c) => c.id === id)) id += '-1';
          inbox = { id, name: '未分类', icon: '' };
          data.categories.push(inbox);
        }
        data.tasks.forEach((t) => { if (removedIds.has(t.catId)) t.catId = inbox.id; });
      }
      data.activeCat = ALL_VIEW;
      data.nextVersion = 1;
    }
    if (!data.categories.length) {
      data.categories = [
        { id: 'work', name: '工作', icon: '' },
        { id: 'research', name: '科研', icon: '' },
        { id: 'personal', name: '生活', icon: '' },
      ];
    }
    // Keep imported/orphaned tasks accessible without assigning an unrelated list.
    const categoryIds = new Set(data.categories.map((c) => c.id));
    const orphans = data.tasks.filter((t) => !categoryIds.has(t.catId));
    if (orphans.length) {
      let inbox = data.categories.find((c) => c.name === '未分类');
      if (!inbox) {
        let id = 'next-inbox';
        while (categoryIds.has(id)) id += '-1';
        inbox = { id, name: '未分类', icon: '' };
        data.categories.push(inbox);
      }
      orphans.forEach((t) => { t.catId = inbox.id; });
    }
    const valid = (id) => data.categories.some((c) => c.id === id);
    if (data.activeCat !== ALL_VIEW && !valid(data.activeCat)) data.activeCat = ALL_VIEW;
    if (!valid(data.addCat)) data.addCat = valid(previousView) ? previousView : data.categories[0].id;
    data.appearance = normalizeAppearance(data.appearance);
    return data;
  }

  function tasksForView(data, view = data.activeCat) {
    return view === ALL_VIEW ? data.tasks : data.tasks.filter((t) => t.catId === view);
  }

  function destinationCategory(data) {
    const id = data.activeCat === ALL_VIEW ? data.addCat : data.activeCat;
    return data.categories.some((c) => c.id === id) ? id : data.categories[0].id;
  }

  return Object.freeze({ ALL_VIEW, THEMES, normalizeAppearance, migrateData, tasksForView, destinationCategory });
});
