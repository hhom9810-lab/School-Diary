// Вход, меню и переключение страниц
const root = document.getElementById('app');
let renderNo = 0;

function setLang(value) {
  lang = value;
  store.set('lang', value);
  document.documentElement.lang = value;
  document.title = t('app');
  closeModal();
  me ? render() : showLogin();
}

function switches() {
  return h('div', { class: 'row' },
    [['tg', 'Тоҷикӣ'], ['ru', 'Русский']].map(([v, label]) => h('button', { type: 'button', class: 'btn small' + (lang === v ? ' active' : ''), onclick: () => setLang(v) }, label)),
    h('button', { type: 'button', class: 'btn small', title: t('theme'), 'aria-label': t('theme'), onclick: toggleTheme }, '◐'));
}

function toggleTheme() {
  const next = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
  document.documentElement.dataset.theme = next;
  store.set('theme', next);
}

async function showLogin() {
  renderNo++;
  closeModal();
  const login = h('input', { name: 'login', autocomplete: 'username', required: true });
  const password = h('input', { type: 'password', autocomplete: 'current-password', required: true });
  const error = h('div', { class: 'error' });
  const demo = h('div', {});
  root.replaceChildren(h('div', { class: 'login' }, h('form', {
    onsubmit: async e => {
      e.preventDefault();
      try { await api('/login', 'POST', { login: login.value, password: password.value }); location.hash = ''; await start(); }
      catch (err) { error.textContent = err.message; }
    }
  }, switches(), h('div', {}, h('h1', {}, t('app')), h('div', { class: 'muted' }, t('subtitle'))),
    h('label', { class: 'field' }, h('span', {}, t('login')), login),
    h('label', { class: 'field' }, h('span', {}, t('password')), password),
    error, h('button', { class: 'btn primary' }, t('signin')), demo)));
  const info = await fetch('/api/demo').then(r => r.json()).catch(() => null);
  if (info?.show) demo.append(h('div', { class: 'muted', style: 'font-size:13px;margin-bottom:6px' }, t('demo')),
    h('div', { class: 'row' }, [['student', 'student1'], ['parent', 'parent1'], ['teacher', 'teacher1'], ['director', 'director'], ['admin', 'admin']].map(([role, name]) =>
      h('button', { type: 'button', class: 'btn small', onclick: () => { login.value = name; password.value = role + '123'; } }, t('role_' + role)))));
}

async function render() {
  if (!me) return;
  const no = ++renderNo;
  const list = pages[me.role].filter(p => !p.show || p.show());
  const page = list.find(p => '#' + p.id === location.hash) || list[0];
  const title = t(page.title || page.id);
  const content = h('div', { class: 'content' }, h('div', { class: 'muted' }, '…'));
  const childSelect = me.role === 'parent' && me.students.length > 1 &&
    select(me.students.map(s => [s.id, `${s.fullName} (${s.className})`]), state.studentId, v => { state.studentId = Number(v); render(); });
  root.replaceChildren(h('div', { class: 'layout' },
    h('nav', { class: 'side' }, h('div', { class: 'brand' }, t('app')), h('div', { class: 'role' }, t('role_' + me.role)),
      list.map(p => h('a', { href: '#' + p.id, class: p === page ? 'active' : '' }, t(p.title || p.id), p.id === 'messages' && me.unread > 0 && p !== page && h('span', { class: 'badge' }, me.unread))),
      h('div', { class: 'foot' }, switches(), h('button', { class: 'btn', onclick: async () => { await api('/logout', 'POST'); me = null; showLogin(); } }, t('logout')))),
    h('main', {}, h('header', { class: 'top' }, h('div', {}, h('h1', {}, title), h('div', { class: 'muted' }, `${me.fullName} · ${fmtDate(me.today)}`)), childSelect && h('div', {}, childSelect)), content)));
  try {
    const nodes = await page.view();
    if (no === renderNo) content.replaceChildren(...[nodes].flat(4).filter(Boolean));
  } catch (e) {
    if (no === renderNo && me) content.replaceChildren(h('div', { class: 'panel error' }, e.message));
  }
}

async function start() {
  try { me = await api('/me'); } catch { return; }
  Object.assign(state, { quarter: me.quarter, studentId: me.students[0]?.id, courseId: null, classId: null, viewCourse: null });
  Object.assign(state.userFilter, { role: '', search: '', classId: '', page: 1 });
  render();
}

window.addEventListener('hashchange', () => { closeModal(); render(); });
document.documentElement.dataset.theme = store.get('theme', 'light');
document.documentElement.lang = lang;
document.title = t('app');
start();
