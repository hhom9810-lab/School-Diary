// Общие функции: язык, запросы к API, построение элементов, окна
const store = {
  get(k, d) { try { return localStorage.getItem(k) || d; } catch { return d; } },
  set(k, v) { try { localStorage.setItem(k, v); } catch { } }
};
let lang = store.get('lang', 'tg');
let me = null;
const pages = {};            // роль -> список разделов

const t = k => I18N[lang][k] ?? k;
const subj = s => lang === 'tg' ? s.nameTg : s.nameRu;
const fmtDate = d => d ? d.slice(0, 10).split('-').reverse().join('.') : '';
const fmtTime = d => `${fmtDate(d)} ${d.slice(11, 16)}`;
const num = v => v ?? '—';

// Элементы создаются через DOM, пользовательский текст никогда не вставляется как HTML
function h(tag, attrs, ...children) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs || {})) {
    if (v === null || v === undefined || v === false) continue;
    if (k.startsWith('on')) el.addEventListener(k.slice(2), v);
    else if (k === 'class') el.className = v;
    else if (k === 'value') el.dataset.value = v;
    else el.setAttribute(k, v === true ? '' : v);
  }
  for (const c of children.flat(3)) if (c !== null && c !== undefined && c !== false) el.append(c);
  if (el.dataset.value !== undefined) el.value = el.dataset.value;
  return el;
}

async function api(url, method = 'GET', body) {
  const res = await fetch('/api' + url, { method, headers: body ? { 'Content-Type': 'application/json' } : {}, body: body ? JSON.stringify(body) : undefined });
  if (res.status === 401 && url !== '/login') { me = null; showLogin(); throw new Error('auth'); }
  const data = await res.json().catch(() => null);
  if (!res.ok) {
    const code = data?.error || (res.status === 403 ? 'forbidden' : 'server');
    throw new Error(t('err_' + code));
  }
  return data;
}

function toast(text, bad) {
  const el = document.getElementById('toast');
  el.textContent = text;
  el.className = 'show' + (bad ? ' bad' : '');
  clearTimeout(el.timer);
  el.timer = setTimeout(() => el.className = '', 3000);
}

const closeModal = () => document.getElementById('modal').replaceChildren();

// Универсальная форма: fields = [{name,label,type,options,value,required}]
function formModal(title, fields, onSave, extra) {
  const inputs = {};
  const error = h('div', { class: 'error' });
  const rows = fields.map(f => {
    let input;
    if (f.type === 'select' || f.type === 'multi') {
      input = h('select', { multiple: f.type === 'multi', size: f.type === 'multi' ? 7 : null },
        f.options.map(([v, label]) => h('option', { value: v }, label)));
      if (f.type === 'multi') [...input.options].forEach(o => o.selected = (f.value || []).map(String).includes(o.value));
      else if (f.value !== undefined && f.value !== null) input.value = f.value;
    } else if (f.type === 'textarea') { input = h('textarea', {}); input.value = f.value ?? ''; }
    else if (f.type === 'checkbox') { input = h('input', { type: 'checkbox' }); input.checked = !!f.value; }
    else { input = h('input', { type: f.type || 'text', min: f.min, max: f.max, required: f.required }); input.value = f.value ?? ''; }
    inputs[f.name] = input;
    return f.type === 'checkbox' ? h('label', { class: 'check' }, input, f.label)
      : h('label', { class: 'field' }, h('span', {}, f.label), input, f.type === 'multi' && h('span', {}, t('multi')));
  });
  const form = h('form', {
    onsubmit: async e => {
      e.preventDefault();
      const values = {};
      for (const f of fields) {
        const i = inputs[f.name];
        values[f.name] = f.type === 'checkbox' ? i.checked : f.type === 'multi' ? [...i.selectedOptions].map(o => Number(o.value)) : i.value;
      }
      try { await onSave(values); closeModal(); toast(t('saved')); render(); }
      catch (err) { error.textContent = err.message; }
    }
  }, h('h2', { style: 'margin:0' }, title), extra, rows, error,
    h('div', { class: 'row' }, h('button', { class: 'btn primary' }, t('save')), h('button', { class: 'btn', type: 'button', onclick: closeModal }, t('cancel'))));
  document.getElementById('modal').replaceChildren(h('div', { class: 'back', onmousedown: e => e.target === e.currentTarget && closeModal() }, form));
}

async function remove(url) {
  if (!confirm(t('confirm') + '?')) return;
  try { await api(url, 'DELETE'); closeModal(); toast(t('saved')); render(); } catch (e) { toast(e.message, true); }
}

function table(headers, rows) {
  if (!rows.length) return h('div', { class: 'panel empty' }, t('nodata'));
  return h('div', { class: 'table-wrap' }, h('table', {},
    h('thead', {}, h('tr', {}, headers.map(x => h('th', {}, x)))),
    h('tbody', {}, rows.map(r => h('tr', {}, r.map(c => h('td', {}, c)))))));
}

const markClass = v => 'mark' + (v < 5 ? ' low' : v < 7 ? ' mid' : '');
const markChip = (v, title) => v == null ? '—' : h('span', { class: markClass(v), title }, v);
const stat = (value, label) => h('div', { class: 'stat' }, h('b', {}, num(value)), h('span', {}, label));
const bars = (items, max = 10) => h('div', { class: 'panel' }, items.length ? items.map(([label, value, shown]) =>
  h('div', { class: 'bar' }, h('span', {}, label), h('div', {}, h('i', { style: `width:${Math.min(100, 100 * value / (max || 1))}%` })), h('b', {}, shown ?? value))) : h('div', { class: 'empty' }, t('nodata')));

function select(options, value, onchange) {
  const el = h('select', { onchange: e => onchange(e.target.value) }, options.map(([v, label]) => h('option', { value: v }, label)));
  el.value = value;
  return el;
}

// Выбранные фильтры сохраняются при перерисовке страницы
const state = {};
const quarterSelect = () => select([1, 2, 3, 4].map(q => [q, `${t('quarter')} ${q}`]), state.quarter, v => { state.quarter = Number(v); render(); });
const dayNames = () => [1, 2, 3, 4, 5, 6].map(d => [d, t('day' + d)]);

function downloadCsv(name, rows) {
  // BOM нужен, чтобы Excel правильно открыл кириллицу; формулы обезвреживаются апострофом
  const cell = v => { let s = String(v ?? ''); if (/^[=+\-@]/.test(s)) s = "'" + s; return `"${s.replaceAll('"', '""')}"`; };
  const blob = new Blob(['﻿' + rows.map(r => r.map(cell).join(';')).join('\r\n')], { type: 'text/csv;charset=utf-8' });
  const a = h('a', { href: URL.createObjectURL(blob), download: name });
  a.click();
  URL.revokeObjectURL(a.href);
}

function weekGrid(slots, { teacherView, onDelete } = {}) {
  return h('div', { class: 'week' }, dayNames().map(([d, name]) => {
    const list = slots.filter(s => s.day === d);
    return h('div', { class: 'panel', style: 'margin:0' }, h('h2', { style: 'margin:0 0 6px' }, name),
      list.length ? list.map(s => h('div', { class: 'lesson' }, h('b', {}, s.number),
        h('div', {}, subj(s.subject), h('small', {}, teacherView ? s.className : s.teacher)),
        h('div', {}, h('small', {}, s.room), onDelete && h('button', { class: 'btn small danger', title: t('delete'), onclick: () => onDelete(s) }, '×'))))
        : h('div', { class: 'muted' }, t('nolessons')));
  }));
}

function reportTable(rows, name) {
  const headers = [t('subject'), ...[1, 2, 3, 4].map(q => `${q} ${t('q')}`), t('year'), t('average')];
  return [h('div', { class: 'toolbar' },
    h('button', { class: 'btn', onclick: () => print() }, t('print')),
    h('button', { class: 'btn', onclick: () => downloadCsv('report.csv', [[name], headers, ...rows.map(r => [subj(r.subject), ...r.quarters.map(q => q.final), r.year, r.average])]) }, t('export'))),
  table(headers, rows.map(r => [h('div', {}, subj(r.subject), h('div', { class: 'muted' }, r.teacher)),
    ...r.quarters.map(q => markChip(q.final)), markChip(r.year), num(r.average)]))];
}
