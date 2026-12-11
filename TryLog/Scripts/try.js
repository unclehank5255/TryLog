// Try 頁：手機圖例開關、底部提示關掉後不再出現、試試新方法視窗。
(function () {
  var HINT_KEY = 'tl-try-hint';
  var $ = function (id) { return document.getElementById(id); };

  var legendBtn = document.querySelector('.lg-btn');
  var legend = $('tryLegend');
  legendBtn.addEventListener('click', function () {
    var open = legend.classList.toggle('open');
    legendBtn.setAttribute('aria-expanded', open);
  });

  var hint = $('tryHint');
  if (hint) {
    var off = false;
    try { off = localStorage.getItem(HINT_KEY) === 'off'; } catch (e) { }
    hint.hidden = off;
    hint.querySelector('.hint-x').addEventListener('click', function () {
      try { localStorage.setItem(HINT_KEY, 'off'); } catch (e) { }
      hint.hidden = true;
    });
  }

  // ---- 試試新方法 ----
  var dialog = $('newAttemptDialog');
  var form = $('newAttemptForm');
  var goal = $('nwGoal');
  var fixed = $('nwGoalFixed');
  var what = $('nwWhat');
  var parts = dialog.dataset.today.split('-');
  var today = new Date(+parts[0], +parts[1] - 1, +parts[2]);

  function md(d) { return (d.getMonth() + 1) + '/' + d.getDate(); }

  function selectedDays() {
    var checked = form.querySelector('input[name="Form.AttemptDays"]:checked');
    return checked ? +checked.value : 7;
  }

  function render() {
    var opt = goal.options[goal.selectedIndex];
    var picked = opt && !opt.disabled ? opt : null;
    $('nwMeta').textContent = picked ? opt.textContent + '・第 ' + opt.dataset.no + ' 次實驗' : '先選一個目標';
    $('nwFreq').textContent = picked ? opt.dataset.freq : '—';
    $('nwAdopt').hidden = !(picked && opt.dataset.adopted);

    var last = $('nwLast');
    var minus = picked ? opt.dataset.minus : '';
    last.hidden = !minus;
    if (minus) {
      var spans = last.querySelectorAll('span');
      spans[0].textContent = opt.dataset.last;
      spans[1].textContent = minus;
    }

    var text = what.value.trim();
    $('nwCnt').textContent = what.value.length;
    $('pvWhat').textContent = text || '…';
    var days = selectedDays();
    var end = new Date(today); end.setDate(end.getDate() + days - 1);
    $('pvWeeks').textContent = (days / 7) + ' 週';
    $('pvRange').textContent = md(today) + '～' + md(end) + (picked ? '・' + opt.dataset.freq + '打卡' : '');
    $('nwGo').disabled = !text || !picked;
  }

  function open(goalId) {
    var hasErrors = dialog.dataset.show === 'true';
    dialog.dataset.show = 'false';
    if (!hasErrors) {
      what.value = '';
      form.querySelector('input[name="Form.AttemptDays"][value="7"]').checked = true;
      form.querySelectorAll('.error').forEach(function (e) { e.textContent = ''; });
    }

    if (goalId) {
      goal.value = goalId;
      goal.disabled = true;
      fixed.value = goalId;
      fixed.disabled = false;
      $('nwGoalHint').textContent = '自動帶入';
    } else {
      goal.disabled = false;
      fixed.disabled = true;
      $('nwGoalHint').textContent = '一個目標一次只試一個方法，正在試的目標不能選。';
      var cur = goal.options[goal.selectedIndex];
      if (!cur || cur.disabled) {
        var first = [].find.call(goal.options, function (o) { return !o.disabled; });
        if (first) goal.value = first.value;
      }
    }
    render();
    dialog.showModal();
    what.focus();
  }

  document.addEventListener('click', function (e) {
    var btn = e.target.closest('[data-new-attempt]');
    if (btn && !btn.disabled) open(btn.dataset.newAttempt);
  });
  // 點視窗外面也能關（11/25 決定）
  dialog.addEventListener('click', function (e) { if (e.target === dialog) dialog.close(); });
  goal.addEventListener('change', render);
  what.addEventListener('input', render);
  form.addEventListener('change', render);
  form.addEventListener('submit', function () { $('nwGo').disabled = true; });

  if (dialog.dataset.show === 'true') open(null);
})();
