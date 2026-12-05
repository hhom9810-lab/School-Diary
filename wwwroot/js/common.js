// Разделы, общие для всех ролей
const PageAnnouncements = {
  id: 'announcements', async view() {
    const list = await api('/announcements');
    const canPost = ['admin', 'director', 'teacher'].includes(me.role);
    const add = async () => {
      let classes = await api('/classes');
      if (me.role === 'teacher') {
        const own = new Set([...(await api('/journal/courses')).map(c => c.classId), ...me.homeroom.map(c => c.id)]);
        classes = classes.filter(c => own.has(c.id));
      }
      const audiences = me.role === 'teacher' ? ['class'] : ['all', 'teachers', 'students', 'parents', 'class'];
      formModal(t('publish'), [
        { name: 'title', label: t('title'), required: true },
        { name: 'body', label: t('text'), type: 'textarea' },
        { name: 'audience', label: t('audience'), type: 'select', options: audiences.map(a => [a, t('aud_' + a)]) },
        { name: 'classId', label: t('class'), type: 'select', options: classes.map(c => [c.id, c.name]) },
      ], v => api('/announcements', 'POST', { ...v, classId: v.audience === 'class' ? Number(v.classId) : null }));
    };
    return [canPost && h('div', { class: 'toolbar' }, h('button', { class: 'btn primary', onclick: add }, '+ ' + t('publish'))),
    list.length ? list.map(a => h('div', { class: 'panel' },
      h('h2', { style: 'margin:0' }, a.title),
      h('div', { class: 'muted' }, `${fmtTime(a.createdAt)} · ${a.author} · ${t('aud_' + a.audience)} ${a.className || ''}`),
      h('p', { class: 'pre', style: 'margin-top:8px' }, a.body),
      a.canDelete && h('button', { class: 'btn small danger', onclick: () => remove('/announcements/' + a.id) }, t('delete'))))
      : h('div', { class: 'panel empty' }, t('nodata'))];
  }
};

const PageMessages = {
  id: 'messages', async view() {
    const [list, contacts] = await Promise.all([api('/messages'), api('/contacts')]);
    me.unread = 0;
    const write = toId => formModal(t('newmessage'), [
      { name: 'toId', label: t('to'), type: 'select', value: toId, options: contacts.map(c => [c.id, `${c.fullName} — ${t('role_' + c.role)}`]) },
      { name: 'text', label: t('text'), type: 'textarea' },
    ], v => api('/messages', 'POST', { toId: Number(v.toId), text: v.text }));
    return [h('div', { class: 'toolbar' }, h('button', { class: 'btn primary', onclick: () => write() }, '+ ' + t('newmessage'))),
    list.length ? list.map(m => h('div', { class: 'panel' },
      h('div', { class: 'muted' }, `${fmtTime(m.sentAt)} · ${m.incoming ? t('from') : t('foryou')}: ${m.other} `, m.unread && h('span', { class: 'badge' }, t('new'))),
      h('p', { class: 'pre' }, m.text),
      m.incoming && h('button', { class: 'btn small', onclick: () => write(m.otherId) }, t('reply'))))
      : h('div', { class: 'panel empty' }, t('nodata'))];
  }
};

const PageProfile = {
  id: 'profile', async view() {
    const change = () => formModal(t('changepass'), [
      { name: 'oldPassword', label: t('oldpass'), type: 'password' },
      { name: 'newPassword', label: t('newpass'), type: 'password' },
    ], v => api('/password', 'POST', v));
    return h('div', { class: 'panel' },
      h('h2', { style: 'margin:0 0 8px' }, me.fullName),
      h('p', {}, `${t('login')}: ${me.login}`), h('p', {}, `${t('role')}: ${t('role_' + me.role)}`),
      me.phone && h('p', {}, `${t('phone')}: ${me.phone}`),
      h('button', { class: 'btn', style: 'margin-top:12px', onclick: change }, t('changepass')));
  }
};
const shared = [PageAnnouncements, PageMessages, PageProfile];
