// Goal 頁：新增目標視窗（頻率、開始日期提示、範本帶入）。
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
  }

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
    if (!count || n === 7 || !start) return;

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

  function open(template) {
    $('goalName').value = template.name || '';
    $('goalWhy').value = template.why || '';
    $('goalStart').value = dialog.dataset.today;
    $('goalRemind').value = '';
    daysPerWeek.value = template.days || 7;
    form.elements['Form.FrequencyType'].value = 'DaysPerWeek';
    weekdays.forEach(function (w) { w.checked = false; });
    form.querySelectorAll('.error').forEach(function (e) { e.textContent = ''; });
    render();
    dialog.showModal();
    $('goalName').focus();
  }

  document.querySelectorAll('[data-new-goal]').forEach(function (button) {
    button.addEventListener('click', function () { open(button.dataset); });
  });
  $('daysMinus').addEventListener('click', function () { step(-1); });
  $('daysPlus').addEventListener('click', function () { step(1); });
  $('clearRemind').addEventListener('click', function () { $('goalRemind').value = ''; });
  form.addEventListener('change', render);
  // 連點兩下會送出兩次，建立兩個一樣的目標
  form.addEventListener('submit', function () { $('goalSave').disabled = true; });
  // 按上一頁回來時，瀏覽器會還原剛才停用的按鈕
  addEventListener('pageshow', render);

  render();
  if (dialog.dataset.show === 'true') dialog.showModal();
})();
