// Панель администратора
(() => {
  const roles = ['admin', 'director', 'teacher', 'student', 'parent'];
  state.userFilter = { role: '', search: '', classId: '', page: 1 };

  async function userForm(user) {
    const [classes, subjects, students, links] = await Promise.all([api('/classes'), api('/subjects'), api('/admin/students'),
      user ? api(`/admin/users/${user.id}/links`) : { subjectIds: [], childIds: [] }]);
    const role = user?.role ?? (state.userFilter.role || 'student');
    const show = (r) => {
      const fields = [
        { name: 'fullName', label: t('fullname'), value: r.fullName, required: true },
        { name: 'login', label: t('login'), value: r.login, required: true },
        { name: 'password', label: user ? t('passhint') : t('password'), type: 'password' },
        { name: 'phone', label: t('phone'), value: r.phone },
        { name: 'isActive', label: t('active'), type: 'checkbox', value: r.isActive },
      ];
      if (r.role === 'student') fields.push(
        { name: 'classId', label: t('class'), type: 'select', value: r.classId, options: classes.map(c => [c.id, c.name]) },
        { name: 'birthDate', label: t('birth'), type: 'date', value: r.birthDate });
      if (r.role === 'teacher') fields.push({ name: 'subjectIds', label: t('subjects'), type: 'multi', value: links.subjectIds, options: subjects.map(s => [s.id, subj(s)]) });
      if (r.role === 'parent') fields.push({ name: 'childIds', label: t('children'), type: 'multi', value: links.childIds, options: students.map(s => [s.id, s.name]) });
      // Роль выбирается только при создании: от неё зависит набор полей
      const roleBox = !user && h('label', { class: 'field' }, h('span', {}, t('role')),
        select(roles.map(x => [x, t('role_' + x)]), r.role, v => show({ ...r, role: v })));
      formModal(user ? t('edit') : t('add'), fields, v => api('/admin/users' + (user ? '/' + user.id : ''), user ? 'PUT' : 'POST',
        { ...v, role: r.role, classId: v.classId ? Number(v.classId) : null, birthDate: v.birthDate || null }), roleBox);
    };
    show(user ?? { role, isActive: true });
  }

  const users = {
    id: 'users', async view() {
      const f = state.userFilter;
      const classes = await api('/classes');
      const d = await api('/admin/users?' + new URLSearchParams(Object.entries(f).filter(([, v]) => v !== '')));
      const set = patch => { Object.assign(f, { page: 1 }, patch); render(); };
      const search = h('input', { placeholder: t('search'), 'aria-label': t('search'), onchange: e => set({ search: e.target.value }) });
      search.value = f.search;
      const last = Math.max(1, Math.ceil(d.total / d.pageSize));
      return [h('div', { class: 'toolbar' }, search,
        select([['', t('allroles')], ...roles.map(r => [r, t('role_' + r)])], f.role, v => set({ role: v })),
        select([['', t('allclasses')], ...classes.map(c => [c.id, c.name])], f.classId, v => set({ classId: v })),
        h('button', { class: 'btn primary', onclick: () => userForm() }, '+ ' + t('add'))),
        table([t('fullname'), t('login'), t('role'), t('class'), t('status'), ''], d.items.map(u => [u.fullName, u.login, t('role_' + u.role), u.className || '', u.isActive ? t('active') : t('blocked'),
          h('button', { class: 'btn small', onclick: () => userForm(u) }, t('edit'))])),
        h('div', { class: 'toolbar', style: 'margin-top:12px' },
          h('button', { class: 'btn', disabled: d.page <= 1, onclick: () => { f.page--; render(); } }, '←'),
          h('span', {}, `${d.page} / ${last} · ${t('total')}: ${d.total}`),
          h('button', { class: 'btn', disabled: d.page >= last, onclick: () => { f.page++; render(); } }, '→'))];
    }
  };

  const classes = {
    id: 'classes', async view() {
      const [list, teachers] = await Promise.all([api('/classes'), api('/admin/teachers')]);
      const form = c => formModal(c ? t('edit') : t('add'), [
        { name: 'grade', label: t('class'), type: 'number', min: 1, max: 11, value: c?.grade ?? 1 },
        { name: 'letter', label: t('letter'), value: c?.letter ?? 'В' },
        { name: 'room', label: t('room'), value: c?.room },
        { name: 'homeroomTeacherId', label: t('homeroom'), type: 'select', value: c?.homeroomTeacherId ?? '', options: [['', t('none')], ...teachers.map(x => [x.id, x.fullName])] },
      ], v => api('/admin/classes' + (c ? '/' + c.id : ''), c ? 'PUT' : 'POST', { grade: Number(v.grade), letter: v.letter, room: v.room, homeroomTeacherId: v.homeroomTeacherId ? Number(v.homeroomTeacherId) : null }));
      return [h('div', { class: 'toolbar' }, h('button', { class: 'btn primary', onclick: () => form() }, '+ ' + t('add'))),
      table([t('class'), t('homeroom'), t('students'), t('room'), ''], list.map(c => [c.name, c.homeroom || '—', c.students, c.room,
      h('div', { class: 'row' }, h('button', { class: 'btn small', onclick: () => form(c) }, t('edit')), h('button', { class: 'btn small danger', onclick: () => remove('/admin/classes/' + c.id) }, t('delete')))]))];
    }
  };

  const subjects = {
    id: 'subjects', async view() {
      const list = await api('/subjects');
      const form = s => formModal(s ? t('edit') : t('add'), [
        { name: 'nameRu', label: t('nameru'), value: s?.nameRu },
        { name: 'nameTg', label: t('nametg'), value: s?.nameTg },
        { name: 'minGrade', label: t('fromclass'), type: 'number', min: 1, max: 11, value: s?.minGrade ?? 1 },
        { name: 'maxGrade', label: t('toclass'), type: 'number', min: 1, max: 11, value: s?.maxGrade ?? 11 },
      ], v => api('/admin/subjects' + (s ? '/' + s.id : ''), s ? 'PUT' : 'POST', { ...v, minGrade: Number(v.minGrade), maxGrade: Number(v.maxGrade) }));
      return [h('div', { class: 'toolbar' }, h('button', { class: 'btn primary', onclick: () => form() }, '+ ' + t('add'))),
      table([t('nameru'), t('nametg'), t('class'), ''], list.map(s => [s.nameRu, s.nameTg, `${s.minGrade}–${s.maxGrade}`,
      h('div', { class: 'row' }, h('button', { class: 'btn small', onclick: () => form(s) }, t('edit')), h('button', { class: 'btn small danger', onclick: () => remove('/admin/subjects/' + s.id) }, t('delete')))]))];
    }
  };

  const schedule = {
    id: 'schedule', async view() {
      const picker = await DirectorPages.classPicker();
      const [courses, slots, allSubjects, teachers, classList] = await Promise.all([api('/journal/courses?classId=' + state.classId),
        api('/schedule?classId=' + state.classId), api('/subjects'), api('/admin/teachers'), api('/classes')]);
      const grade = classList.find(c => c.id === state.classId).grade;
      const assign = () => formModal(t('assign'), [
        { name: 'subjectId', label: t('subject'), type: 'select', options: allSubjects.filter(s => grade >= s.minGrade && grade <= s.maxGrade).map(s => [s.id, subj(s)]) },
        { name: 'teacherId', label: t('teacher'), type: 'select', options: teachers.map(x => [x.id, `${x.fullName} (${allSubjects.filter(s => x.subjectIds.includes(s.id)).map(subj).join(', ')})`]) },
        { name: 'hoursPerWeek', label: t('hours'), type: 'number', min: 1, max: 10, value: 2 },
      ], v => api('/admin/courses', 'POST', { classId: state.classId, subjectId: Number(v.subjectId), teacherId: Number(v.teacherId), hoursPerWeek: Number(v.hoursPerWeek) }));
      const lesson = () => formModal(t('addlesson'), [
        { name: 'courseId', label: t('subject'), type: 'select', options: courses.map(c => [c.id, `${subj(c.subject)} — ${c.teacher}`]) },
        { name: 'day', label: t('day'), type: 'select', options: dayNames() },
        { name: 'number', label: t('lessonno'), type: 'select', options: [1, 2, 3, 4, 5, 6, 7].map(n => [n, n]) },
        { name: 'room', label: t('room'), value: classList.find(c => c.id === state.classId).room },
      ], v => api('/admin/schedule', 'POST', { courseId: Number(v.courseId), day: Number(v.day), number: Number(v.number), room: v.room }));
      return [h('div', { class: 'toolbar' }, picker, h('button', { class: 'btn primary', onclick: lesson }, '+ ' + t('addlesson')), h('button', { class: 'btn', onclick: assign }, t('assign'))),
        weekGrid(slots, { onDelete: s => remove('/admin/schedule/' + s.id) }),
        h('h2', {}, t('load')), table([t('subject'), t('teacher'), t('hours')], courses.map(c => [subj(c.subject), c.teacher, `${slots.filter(s => s.courseId === c.id).length} / ${c.hoursPerWeek}`]))];
    }
  };

  const audit = {
    id: 'audit', async view() {
      const list = await api('/admin/audit');
      return table([t('date'), t('user'), t('action'), t('details')], list.map(a => [fmtTime(a.at), a.user, a.action, a.details]));
    }
  };

  pages.admin = [DirectorPages.stats, users, classes, subjects, schedule, DirectorPages.journals, audit, ...shared];
})();
