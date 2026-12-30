// Goal 頁：新增／編輯目標視窗（頻率、開始日期提示、範本帶入），和目標的選單、排序、封存、刪除。
(function () {
  var dialog = document.getElementById('goalDialog');
  var form = document.getElementById('goalForm');
  var $ = function (id) { return document.getElementById(id); };
  var name = $('goalName');
  var counts = Array.from(form.querySelectorAll('[name="Form.DaysPerWeek"]'));
  var weekdays = Array.from(form.querySelectorAll('[name="Form.Weekdays"]'));

  function isCountMode() {
    return form.elements['Form.FrequencyType'].value === 'DaysPerWeek';
  }

  function render() {
    var count = isCountMode();
    var isMissing = !count && !weekdays.some(function (w) { return w.checked; });
    $('goalCnt').textContent = name.value.length;
    $('countBox').hidden = !count;
    $('daysBox').hidden = count;
    $('freqMissing').hidden = !isMissing;
    $('goalSave').disabled = isMissing;
    renderWeekHint(count, Number(form.elements['Form.DaysPerWeek'].value));
    renderRemindHint();
  }

  // 自動提醒開著時，提示這台裝置收不到通知；關著時，提示可以改用行事曆
  function renderRemindHint() {
    var hasTime = !!$('goalRemind').value;
    $('clearRemind').hidden = !hasTime;
    $('remindOptional').hidden = hasTime;
    if ($('calendarHint')) $('calendarHint').hidden = !hasTime || $('goalStart').disabled;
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

  function pickCount(days) {
    counts.forEach(function (c) { c.checked = c.value === String(days); });
  }

  // 新增和編輯共用一個視窗：切換標題、送出網址、開始日期能不能改、提示
  function setMode(editing, started, title) {
    form.action = editing ? dialog.dataset.editUrl : dialog.dataset.createUrl;
    $('goalKicker').textContent = editing ? '編輯目標' : '新增目標';
    $('goalDialogTitle').textContent = title;
    $('goalSave').textContent = editing ? '儲存' : '建立目標';
    $('goalStart').disabled = editing;
    $('goalStart').hidden = editing;
    $('startLock').hidden = !editing;
    $('createHint').hidden = editing;
    $('freqNext').hidden = !(editing && started);
  }

  function clearErrors() {
    form.querySelectorAll('.error').forEach(function (e) { e.textContent = ''; });
  }

  function openEdit(row) {
    var d = row.dataset, flags = Number(d.editWeekdays);
    setMode(true, d.editStarted === 'true', d.goalName);
    $('goalId').value = d.goalId;
    $('goalName').value = d.goalName;
    $('goalWhy').value = d.editWhy || '';
    $('goalStart').value = d.editStart;
    $('startText').textContent = d.editStart.replace(/-/g, '/');
    $('goalRemind').value = d.editRemind || '';
    pickCount(d.editDays);
    form.elements['Form.FrequencyType'].value = d.editFreq;
    weekdays.forEach(function (w) { w.checked = (flags & Number(w.value)) !== 0; });
    clearErrors();
    render();
    dialog.showModal();
    $('goalName').focus();
  }

  function open(template) {
    setMode(false, false, '你想改變哪個習慣？');
    $('goalId').value = '';
    $('goalName').value = template.name || '';
    $('goalWhy').value = '';
    $('goalStart').value = dialog.dataset.today;
    $('goalRemind').value = '';
    pickCount(7);
    form.elements['Form.FrequencyType'].value = 'DaysPerWeek';
    weekdays.forEach(function (w) { w.checked = false; });
    clearErrors();
    render();
    dialog.showModal();
    $('goalName').focus();
  }

  // 打卡後橫幅整塊會換掉，所以掛在 document 上
  document.addEventListener('click', function (e) {
    var button = e.target.closest('[data-new-goal]');
    if (button) open(button.dataset);
    if (e.target.closest('[data-open-archived]')) $('archivedDialog').showModal();
  });
  $('clearRemind').addEventListener('click', function () { $('goalRemind').value = ''; renderRemindHint(); });
  name.addEventListener('input', render);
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

  $('archivedDialog').addEventListener('click', function (e) {
    var restore = e.target.closest('[data-restore]'), del = e.target.closest('[data-delete]');
    if (restore) { restore.disabled = true; submitAction('restore', restore.dataset.restore); }
    else if (del) confirmDelete(del.dataset.delete, del.dataset.name);
  });

  render();
  if (dialog.dataset.show === 'true') dialog.showModal();
})();
