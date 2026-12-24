// Goal 頁：新增／編輯目標視窗（頻率、開始日期提示、範本帶入），和目標的選單、排序、封存、刪除。
(function () {
  var dialog = document.getElementById('goalDialog');
  var form = document.getElementById('goalForm');
  var $ = function (id) { return document.getElementById(id); };
  var daysPerWeek = $('daysPerWeek');
  var weekdays = Array.from(form.querySelectorAll('[name="Form.Weekdays"]'));

  function isCountMode() {
    return form.elements['Form.FrequencyType'].value === 'DaysPerWeek';
  }

  function render() {
    var count = isCountMode(), n = Number(daysPerWeek.value), hint = $('freqHint');
    var picked = weekdays.filter(function (w) { return w.checked; }).map(function (w) { return w.dataset.name; });
    $('countBox').hidden = !count;
    $('daysBox').hidden = count;
    $('daysText').textContent = n;
    $('daysMinus').disabled = n <= 1;
    $('daysPlus').disabled = n >= 7;

    var missing = !count && picked.length === 0;
    hint.classList.toggle('bad', missing);
    $('goalSave').disabled = missing;
    if (missing) hint.textContent = '請至少選一天';
    else if (!count) hint.textContent = '每週' + picked.join('、') + '，共 ' + picked.length + ' 天';
    else hint.textContent = n === 7 ? '每天都做' : '哪天做都可以，做滿 ' + n + ' 天就算達標';
    renderWeekHint(count, n);
    renderRemindHint();
  }

  // 自動提醒關著時沒有這兩個提示
  function renderRemindHint() {
    if (!$('remindOff')) return;
    var state = $('goalRemind').value && window.tryLogPush ? window.tryLogPush.state : '';
    $('remindOff').hidden = state !== 'off';
    $('remindBlocked').hidden = state !== 'blocked';
  }
  document.addEventListener('pushstate', renderRemindHint);

  // 日期字串直接拆開算：new Date('2026-12-02') 會當成 UTC，在美洲時區會少一天
  function parseDate(value) {
    var p = value.split('-').map(Number);
    return new Date(p[0], p[1] - 1, p[2]);
  }

  function toIso(date) {
    return date.getFullYear() + '-' + String(date.getMonth() + 1).padStart(2, '0') + '-' + String(date.getDate()).padStart(2, '0');
  }

  function renderWeekHint(count, n) {
    var box = $('weekHint'), start = $('goalStart').value;
    box.hidden = true;
    // 編輯時開始日期不能改，不用提示
    if ($('goalStart').disabled || !count || n === 7 || !start) return;

    var date = parseDate(start), left = 7 - (date.getDay() + 6) % 7;
    if (left >= n) return;

    var monday = new Date(date.getFullYear(), date.getMonth(), date.getDate() + left);
    var button = box.querySelector('button');
    box.querySelector('span').textContent = '這週只剩 ' + left + ' 天，做不到 ' + n + ' 天，這週會算沒達標。';
    button.textContent = '改到下週一（' + (monday.getMonth() + 1) + '/' + monday.getDate() + '）';
    button.onclick = function () { $('goalStart').value = toIso(monday); render(); };
    box.hidden = false;
  }

  function step(delta) {
    daysPerWeek.value = Math.min(7, Math.max(1, Number(daysPerWeek.value) + delta));
    render();
  }

  // 新增和編輯共用一個視窗：切換標題、送出網址、開始日期能不能改、提示
  function setMode(editing, started) {
    form.action = editing ? dialog.dataset.editUrl : dialog.dataset.createUrl;
    $('goalDialogTitle').textContent = editing ? '編輯目標' : '新增目標';
    $('goalSave').textContent = editing ? '儲存' : '建立';
    $('goalStart').disabled = editing;
    $('createHint').hidden = editing;
    $('freqNext').hidden = !(editing && started);
  }

  function clearErrors() {
    form.querySelectorAll('.error').forEach(function (e) { e.textContent = ''; });
  }

  function openEdit(row) {
    var d = row.dataset, flags = Number(d.editWeekdays);
    setMode(true, d.editStarted === 'true');
    $('goalId').value = d.goalId;
    $('goalName').value = d.goalName;
    $('goalWhy').value = d.editWhy || '';
    $('goalStart').value = d.editStart;
    $('goalRemind').value = d.editRemind || '';
    daysPerWeek.value = d.editDays;
    form.elements['Form.FrequencyType'].value = d.editFreq;
    weekdays.forEach(function (w) { w.checked = (flags & Number(w.value)) !== 0; });
    clearErrors();
    render();
    dialog.showModal();
    $('goalName').focus();
  }

  function open(template) {
    setMode(false, false);
    $('goalId').value = '';
    $('goalName').value = template.name || '';
    $('goalWhy').value = template.why || '';
    $('goalStart').value = dialog.dataset.today;
    $('goalRemind').value = '';
    daysPerWeek.value = template.days || 7;
    form.elements['Form.FrequencyType'].value = 'DaysPerWeek';
    weekdays.forEach(function (w) { w.checked = false; });
    clearErrors();
    render();
    dialog.showModal();
    $('goalName').focus();
  }

  document.querySelectorAll('[data-new-goal]').forEach(function (button) {
    button.addEventListener('click', function () { open(button.dataset); });
  });
  $('daysMinus').addEventListener('click', function () { step(-1); });
  $('daysPlus').addEventListener('click', function () { step(1); });
  $('clearRemind').addEventListener('click', function () { $('goalRemind').value = ''; renderRemindHint(); });
  form.addEventListener('change', render);
  // 連點兩下會送出兩次，建立兩個一樣的目標
  form.addEventListener('submit', function () { $('goalSave').disabled = true; });
  // 按上一頁回來時，瀏覽器會還原剛才停用的按鈕
  addEventListener('pageshow', render);

  // ---- 目標的選單、排序、已封存 ----
  var actionForm = $('goalAction'), menuRow = null;

  function submitAction(kind, id, mode) {
    actionForm.action = actionForm.dataset[kind];
    actionForm.elements.id.value = id || '';
    actionForm.elements.mode.value = mode || '';
    actionForm.submit();
  }

  function confirmDelete(id, name) {
    $('deleteTitle').textContent = '刪除「' + name + '」？';
    $('deleteOk').onclick = function () { this.disabled = true; submitAction('delete', id); };
    $('deleteDialog').showModal();
  }

  function confirmArchive(id, name, message) {
    $('archiveTitle').textContent = '封存「' + name + '」？';
    $('archiveMessage').textContent = message;
    $('archiveOk').onclick = function () { this.disabled = true; submitAction('archive', id); };
    $('archiveDialog').showModal();
  }

  function openCalendar(d) {
    $('calendarName').textContent = d.goalName;
    $('calendarText').textContent = d.calendarText;
    $('calendarGoogle').href = d.calendarGoogle;
    $('calendarIcs').href = d.calendarIcs;
    $('calendarDialog').showModal();
  }

  // 用捕捉階段先記下是哪一列、換好「釘選」字樣，app.js 量選單寬度時才是對的
  document.addEventListener('click', function (e) {
    var more = e.target.closest('.more[data-menu]');
    if (!more) return;
    menuRow = more.closest('tr');
    $('goalMenu').querySelector('[data-act="pin"]').textContent = menuRow.dataset.pinned === 'true' ? '取消釘選' : '釘選';
    $('goalMenu').querySelector('[data-act="calendar"]').hidden = !menuRow.dataset.calendarGoogle;
  }, true);

  $('goalMenu').addEventListener('click', function (e) {
    var b = e.target.closest('[data-act]');
    if (!b || !menuRow) return;
    $('goalMenu').hidden = true;
    var d = menuRow.dataset;
    switch (b.dataset.act) {
      case 'pin': submitAction('pin', d.goalId); break;
      case 'edit': openEdit(menuRow); break;
      case 'calendar': openCalendar(d); break;
      case 'archive':
        if (d.archive) confirmArchive(d.goalId, d.goalName, d.archive);
        else submitAction('archive', d.goalId);
        break;
      case 'delete': confirmDelete(d.goalId, d.goalName); break;
    }
  });

  $('sortMenu').addEventListener('click', function (e) {
    var b = e.target.closest('[data-sort]');
    if (b && b.getAttribute('aria-checked') !== 'true') submitAction('sort', null, b.dataset.sort);
  });

  $('openArchived').addEventListener('click', function () {
    $('splitMenu').hidden = true;
    $('archivedDialog').showModal();
  });

  $('archivedDialog').addEventListener('click', function (e) {
    var restore = e.target.closest('[data-restore]'), del = e.target.closest('[data-delete]');
    if (restore) { restore.disabled = true; submitAction('restore', restore.dataset.restore); }
    else if (del) confirmDelete(del.dataset.delete, del.dataset.name);
  });

  render();
  if (dialog.dataset.show === 'true') dialog.showModal();
})();
