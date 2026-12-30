// Try 頁的視窗：試試新方法、評估、這輪紀錄。
(function () {
  var $ = function (id) { return document.getElementById(id); };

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
    var checked = form.querySelector('input[name="NewAttempt.AttemptDays"]:checked');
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
      form.querySelector('input[name="NewAttempt.AttemptDays"][value="7"]').checked = true;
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
  goal.addEventListener('change', render);
  what.addEventListener('input', render);
  form.addEventListener('change', render);
  form.addEventListener('submit', function () { $('nwGo').disabled = true; });

  // 點視窗外面也能關（11/25 決定）
  document.querySelectorAll('dialog.try-dlg').forEach(function (d) {
    d.addEventListener('click', function (e) { if (e.target === d) d.close(); });
  });

  // ---- 改名 ----
  var rnDialog = $('renameDialog');
  var rnName = $('rnName');
  var rnOriginal = null;

  function renderRename() {
    var v = rnName.value.trim();
    $('rnCnt').textContent = rnName.value.length;
    $('rnSave').disabled = !v || v === rnOriginal;
  }

  // 按鈕要帶 data-goal-id、data-attempt-no、data-name（紀錄視窗的鉛筆會用到）
  function openRename(btn) {
    $('rnGoal').value = btn.dataset.goalId;
    $('rnNo').value = btn.dataset.attemptNo;
    rnName.value = rnOriginal = btn.dataset.name || '';
    rnDialog.querySelectorAll('.error').forEach(function (e) { e.textContent = ''; });
    renderRename();
    rnDialog.showModal();
    rnName.select();
  }

  rnName.addEventListener('input', renderRename);
  $('renameForm').addEventListener('submit', function () { $('rnSave').disabled = true; });

  // ---- 評估 ----
  var evDialog = $('evaluateDialog');

  // 評估的內容是後端畫的 Partial，每次換掉內容後都要重新接事件
  function setupEvaluate() {
    var evForm = $('evaluateForm');
    if (!evForm) return;
    var weekInputs = evForm.querySelectorAll('input[name="Evaluate.ExtendWeeks"]');
    var stepInputs = evForm.querySelectorAll('input[name="Evaluate.NextStep"]');
    var go = $('evGo'), score = $('evScore'), dayBtn = $('evDays');

    function checkedOf(name) {
      var input = evForm.querySelector('input[name="Evaluate.' + name + '"]:checked');
      return input && !input.disabled ? input.value : null;
    }

    // 換一個答案時，「接下來呢？」回到那個答案的預選
    function preselect() {
      var c = checkedOf('Choice');
      if (c === 'Useful') $('evNextKeep').checked = true;
      if (c === 'NotUseful') $('evNextStop').checked = true;
      if (c === 'Undetermined' && !checkedOf('ExtendWeeks')) weekInputs[0].checked = true;
    }

    function renderEval() {
      var c = checkedOf('Choice');
      var isExtend = c === 'Undetermined', isDone = !!c && !isExtend;
      $('evNext').hidden = !isDone;
      $('evExt').hidden = !isExtend;
      $('evKeep').hidden = c === 'NotUseful';
      // 藏起來的那一組鎖住，才不會跟著送出去
      stepInputs.forEach(function (r) { r.disabled = !isDone || (c === 'NotUseful' && r.value === 'KeepUsing'); });
      weekInputs.forEach(function (r) { r.disabled = !isExtend; });

      // 跟後端一樣從今天起算：今天是第 1 天
      var newEnd = new Date(today);
      newEnd.setDate(newEnd.getDate() + (+checkedOf('ExtendWeeks') || 1) * 7 - 1);
      $('evNewEnd').textContent = md(newEnd);

      go.disabled = !c;
      $('evHint').textContent = !c ? '選一個才能送出' : isExtend ? '先不收進 Log' : '會收進 Log：' + (c === 'Useful' ? '有用' : '沒用');
    }

    evForm.addEventListener('change', function (e) {
      // 先解鎖再預選，鎖住的選項讀不到
      renderEval();
      if (e.target.name === 'Evaluate.Choice') { preselect(); renderEval(); }
    });
    evForm.addEventListener('submit', function (e) {
      e.preventDefault();
      if (go.disabled) return;
      go.disabled = true;
      // 法官敲一下再送出；0.45 秒是槌子落下的時間
      var isStill = matchMedia('(prefers-reduced-motion: reduce)').matches;
      evDialog.querySelector('.ring').classList.add('mon-strike');
      setTimeout(function () { evForm.submit(); }, isStill ? 0 : 450);
    });
    dayBtn.addEventListener('click', function () {
      var open = score.classList.toggle('open');
      $('evDayList').hidden = !open;
      dayBtn.setAttribute('aria-expanded', open);
      dayBtn.textContent = open ? '收起 ▴' : '看這輪紀錄 ▾';
    });
    renderEval();
  }

  function openEvaluate(btn) {
    var url = evDialog.dataset.formUrl + '?goalId=' + encodeURIComponent(btn.dataset.goalId) + '&attemptNo=' + encodeURIComponent(btn.dataset.attemptNo);
    btn.disabled = true;
    fetch(url, { credentials: 'same-origin' })
      .then(function (res) {
        if (!res.ok) throw new Error(res.status);
        return res.text();
      })
      .then(function (html) {
        evDialog.innerHTML = html;
        setupEvaluate();
        // 鎖住的按鈕會失去焦點；先還給它，關掉視窗後焦點才回得來
        btn.disabled = false;
        if (btn.offsetParent) btn.focus({ preventScroll: true });
        evDialog.showModal();
      })
      .catch(function () { btn.disabled = false; alert('現在打不開評估，請重新整理再試一次'); });
  }

  // ---- 這輪紀錄 ----
  var recDialog = $('recordDialog');
  var recCancel = $('recCancel');
  var recStop = $('recStop');

  var recBody = $('recBody');
  var recLoading = 0;   // 連點兩列時，只放最後一次拿回來的內容

  // ---- 原地改名：點鉛筆，標題換成輸入框（照預覽，不另外開視窗） ----
  var recRename = $('recRename');
  var recRnName = $('recRnName');
  var recRnOk = $('recRnOk');

  function renderRecRename() {
    var v = recRnName.value.trim();
    recRnOk.disabled = !v || v === recRename.dataset.name;
  }

  function startRename() {
    $('recTitle').hidden = true;
    recRename.hidden = false;
    $('recRnHint').textContent = recRename.dataset.fresh === 'true'
      ? '今天剛開始的方法還沒有紀錄，想換方法直接改名就好。'
      : '改名不會新增紀錄。要換方法，請先評估目前這個。';
    recRnName.value = recRename.dataset.name;
    recRnOk.disabled = true;
    recRnName.focus();
    recRnName.select();
  }

  function stopRename() {
    recRename.hidden = true;
    $('recTitle').hidden = false;
  }

  $('recPen').addEventListener('click', startRename);
  $('recRnCancel').addEventListener('click', stopRename);
  recRnName.addEventListener('input', renderRecRename);
  recRnName.addEventListener('keydown', function (e) {
    // Esc 只收起改名，不要連紀錄視窗一起關掉
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); stopRename(); }
  });
  recRename.addEventListener('submit', function (e) {
    // 沒改或空白不送（Enter 也會觸發送出）
    if (recRnOk.disabled) { e.preventDefault(); return; }
    setTimeout(function () { recRnOk.disabled = true; }, 0);
  });

  // 點一列：試完的直接評估（裡面就看得到這輪紀錄），其他的看這輪紀錄
  function openRow(row) {
    if (row.dataset.pending === 'true') openEvaluate(row); else openRecord(row);
  }

  // 標題和按鈕用那一列的 data- 屬性先畫好；圓環和每日紀錄跟後端拿（範圍依狀態不同，後端算）
  function openRecord(row) {
    var d = row.dataset;
    var pending = d.pending === 'true';
    var fresh = d.fresh === 'true';
    var adopted = d.adopted === 'true';

    $('recName').textContent = d.name;
    $('recAdopt').hidden = !adopted;
    $('recMeta').textContent = adopted
      ? d.goal + '・第 ' + d.attemptNo + ' 次實驗・' + d.adoptedFrom + ' 起沿用'
      : d.goal + '・第 ' + d.attemptNo + ' 次實驗・' + d.start + '～' + d.end + '（' + d.weeks + ' 週）';

    // 入口按鈕都帶這一筆的目標和編號，點了交給改名、評估、新方法的視窗
    [$('recEarly'), $('recEval')].forEach(function (b) {
      b.dataset.goalId = d.goalId;
      b.dataset.attemptNo = d.attemptNo;
    });
    stopRename();
    $('recRnGoal').value = d.goalId;
    $('recRnNo').value = d.attemptNo;
    recRename.dataset.name = d.name;
    recRename.dataset.fresh = fresh ? 'true' : '';
    $('recNew').dataset.newAttempt = d.goalId;

    // 待評估：直接評估、不改名。今天才開始：不能評估，只能改名或取消（後端也會擋）
    // 沿用中：不用再評估、不改名，可以換新方法（照預覽）
    $('recPen').hidden = pending || adopted;
    $('recFresh').hidden = !fresh;
    $('recEarly').hidden = pending || fresh || adopted;
    $('recEval').hidden = !pending;
    $('recNew').hidden = !adopted;
    recStop.hidden = !adopted;
    recStop.textContent = '暫時不試方法';
    delete recStop.dataset.armed;
    $('stopGoal').value = d.goalId;
    $('stopNo').value = d.attemptNo;
    $('recClose').classList.toggle('primary', !pending);

    var no = ++recLoading;
    recBody.innerHTML = '<p class="rec-msg">載入中…</p>';
    var url = recDialog.dataset.formUrl + '?goalId=' + encodeURIComponent(d.goalId) + '&attemptNo=' + encodeURIComponent(d.attemptNo);
    fetch(url, { credentials: 'same-origin' })
      .then(function (res) {
        if (!res.ok) throw new Error(res.status);
        return res.text();
      })
      .then(function (html) { if (no === recLoading) recBody.innerHTML = html; })
      .catch(function () { if (no === recLoading) recBody.innerHTML = '<p class="rec-msg">現在拿不到紀錄，請重新整理再試一次</p>'; });
    recCancel.hidden = !fresh;
    recCancel.textContent = '取消這個實驗';
    delete recCancel.dataset.armed;
    $('cancelGoal').value = d.goalId;
    $('cancelNo').value = d.attemptNo;

    recDialog.showModal();
  }

  // 按兩下才停用，避免誤觸；停用後回不到沿用中
  recStop.addEventListener('click', function () {
    if (!recStop.dataset.armed) {
      recStop.dataset.armed = 'true';
      recStop.textContent = '確定暫時不試？';
      return;
    }
    recStop.disabled = true;
    $('stopForm').submit();
  });

  // 按兩下才取消，避免誤觸就刪掉
  recCancel.addEventListener('click', function () {
    if (!recCancel.dataset.armed) {
      recCancel.dataset.armed = 'true';
      recCancel.textContent = '確定取消？';
      return;
    }
    recCancel.disabled = true;
    $('cancelForm').submit();
  });

  document.addEventListener('click', function (e) {
    var ev = e.target.closest('[data-evaluate]');
    if (ev && !ev.disabled) {
      if (recDialog.open) recDialog.close();
      openEvaluate(ev);
      return;
    }
    var rn = e.target.closest('[data-rename]');
    if (rn) {
      if (recDialog.open) recDialog.close();
      openRename(rn);
      return;
    }
    // 新方法視窗由上面 [data-new-attempt] 的監聽打開，這裡只負責把紀錄視窗關掉
    if (e.target.closest('#recNew')) {
      recDialog.close();
      return;
    }
    // 列裡面的按鈕（例如「評估」）上面已經處理，這裡只管點列本身
    var row = e.target.closest('[data-try="true"]');
    if (row && !e.target.closest('button')) openRow(row);
  });

  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Enter' && e.key !== ' ') return;
    var row = e.target.closest && e.target.closest('[data-try="true"]');
    if (row && e.target === row) { e.preventDefault(); openRow(row); }
  });

  // ---- 送出有錯、後端重畫頁面時，打開對應的視窗 ----
  if (dialog.dataset.show === 'true') open(null);
  if (rnDialog.dataset.show === 'true') {
    // 原本的名稱不知道，有填就能存
    renderRename();
    rnDialog.showModal();
  }
  if (evDialog.dataset.show === 'true') {
    setupEvaluate();
    evDialog.showModal();
  }

  // ---- 從 Goal 頁點方法進來：跟點那一列一樣（後端已確認是本人、有目前方法） ----
  var openGoal = recDialog.dataset.openGoal;
  var goalRow = openGoal && document.querySelector('[data-try="true"][data-goal-id="' + openGoal + '"]');
  if (goalRow) openRow(goalRow);

  // 視窗打開後拿掉網址上的參數，重新整理才不會又跳出來
  if (window.URLSearchParams && history.replaceState) {
    var url = new URL(location.href);
    if (url.searchParams.has('openGoalId') || url.searchParams.has('newTryGoalId')) {
      url.searchParams.delete('openGoalId');
      url.searchParams.delete('newTryGoalId');
      history.replaceState(history.state, '', url.pathname + url.search + url.hash);
    }
  }
})();
