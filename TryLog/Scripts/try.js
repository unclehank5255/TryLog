// Try 頁的視窗：試試新方法、評估、這輪紀錄。
(function () {
  var $ = function (id) { return document.getElementById(id); };

  // ---- 試試新方法 ----
  var dialog = $('newAttemptDialog');
  var form = $('newAttemptForm');
  var goal = $('nwGoal');
  var what = $('nwWhat');
  var picked = null;   // 選好的目標按鈕，目標的資料都在它的 data- 屬性
  var parts = dialog.dataset.today.split('-');
  var today = new Date(+parts[0], +parts[1] - 1, +parts[2]);

  function md(d) { return (d.getMonth() + 1) + '/' + d.getDate(); }

  function render() {
    $('nwCnt').textContent = what.value.length;
    var checked = form.querySelector('input[name="NewAttempt.AttemptDays"]:checked');
    var end = new Date(today);
    end.setDate(end.getDate() + (checked ? +checked.value : 7) - 1);
    // 「一週 3 天」要唸成「一週做 3 天」，其他的「做」放最後
    var freq = picked.dataset.freq;
    freq = freq.indexOf('一週 ') === 0 ? freq.replace('一週 ', '一週做 ') : freq + '做';
    $('nwRange').textContent = md(today) + ' – ' + md(end) + '，' + freq + '。';
  }

  // 第一步：選目標
  function showPick() {
    dialog.classList.add('picking');
    $('nwKicker').textContent = '試試新方法';
    $('nwTitle').textContent = '想幫哪個目標？';
    $('nwPick').hidden = false;
    form.hidden = true;
  }

  // 第二步：寫方法
  function showWrite(btn, canGoBack) {
    var d = btn.dataset;
    picked = btn;
    goal.value = d.pick;
    dialog.classList.remove('picking');
    $('nwKicker').textContent = '第 ' + d.no + ' 次嘗試';
    $('nwTitle').replaceChildren('你打算怎麼做到', document.createElement('br'), '「' + d.name + '」？');
    $('nwPick').hidden = true;
    form.hidden = false;

    // 換掉的提醒、上次卡在哪、三個句子，一次只出現一種
    var isAdopted = d.adopted === 'true';
    $('nwSwap').hidden = !isAdopted;
    $('nwSwapName').textContent = d.last;
    $('nwLast').hidden = isAdopted || !d.minus;
    $('nwLastName').textContent = d.last;
    $('nwLastMinus').textContent = d.minus;
    $('nwIdeas').hidden = d.no !== '1';
    $('nwBack').hidden = !canGoBack;
    render();
  }

  function open(goalId) {
    var hasErrors = dialog.dataset.show === 'true' && !!form.querySelector('.field-validation-error');
    dialog.dataset.show = 'false';
    if (!hasErrors) {
      // 從 Goal 引導挑了一句過來的，只有第一次打開要帶入
      what.value = (dialog.dataset.ideaText || '').slice(0, what.maxLength);
      dialog.dataset.ideaText = '';
      form.querySelector('input[name="NewAttempt.AttemptDays"][value="7"]').checked = true;
      form.querySelectorAll('.error').forEach(function (e) { e.textContent = ''; });
    }
    var btn = goalId && dialog.querySelector('[data-pick="' + goalId + '"]');
    if (btn) showWrite(btn, false); else showPick();
    dialog.showModal();
    dialog.scrollTop = 0;
    if (btn) { what.focus(); selectBlank(); }
  }

  // 選起第一個空格，直接打字就會蓋掉
  function selectBlank() {
    var at = what.value.indexOf('＿＿');
    if (at >= 0) what.setSelectionRange(at, at + 2);
  }

  document.addEventListener('click', function (e) {
    var btn = e.target.closest('[data-new-attempt]');
    if (btn && !btn.disabled) open(btn.dataset.newAttempt);
  });
  dialog.addEventListener('click', function (e) {
    var pick = e.target.closest('[data-pick]');
    if (pick) {
      showWrite(pick, true);
      what.focus();
      return;
    }
    if (e.target.closest('#nwBack')) {
      showPick();
      picked.focus();
      return;
    }
    var idea = e.target.closest('[data-idea]');
    if (idea) {
      what.value = idea.dataset.idea;
      render();
      what.focus();
      selectBlank();
    }
  });
  what.addEventListener('input', render);
  form.addEventListener('change', render);
  form.addEventListener('submit', function (e) {
    // 只打空白時瀏覽器的必填檢查擋不到，清掉讓它跳提示
    if (!what.value.trim()) { e.preventDefault(); what.value = ''; render(); what.reportValidity(); return; }
    $('nwGo').disabled = true;
  });

  // 點視窗外面也能關（11/25 決定）
  document.querySelectorAll('dialog.try-dlg').forEach(function (d) {
    d.addEventListener('click', function (e) { if (e.target === d) d.close(); });
  });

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

  // 評估和這輪紀錄的內容都是打開時才跟後端拿；btn 是點的那顆按鈕或那一列
  var loading = 0;   // 連點兩列時，只打開最後點的那一個

  function openForm(target, btn, setup, message) {
    var no = ++loading;
    var url = target.dataset.formUrl + '?goalId=' + encodeURIComponent(btn.dataset.goalId) + '&attemptNo=' + encodeURIComponent(btn.dataset.attemptNo);
    btn.disabled = true;
    fetch(url, { credentials: 'same-origin' })
      .then(function (res) {
        if (!res.ok || res.redirected) throw new Error(res.status);
        return res.text();
      })
      .then(function (html) {
        btn.disabled = false;
        if (no !== loading) return;
        target.innerHTML = html;
        setup();
        // 鎖住的按鈕會失去焦點；先還給它，關掉視窗後焦點才回得來
        if (btn.offsetParent) btn.focus({ preventScroll: true });
        target.showModal();
      })
      .catch(function () { btn.disabled = false; alert(message); });
  }

  function openEvaluate(btn) {
    openForm(evDialog, btn, setupEvaluate, '現在打不開評估，請重新整理再試一次');
  }

  // ---- 這輪紀錄 ----
  var recDialog = $('recordDialog');

  // 內容每次打開都會換掉，所以每次都要重新接事件；各種狀態的按鈕不一樣，沒有的就跳過
  function setupRecord() {
    setupRename();

    var stopForm = $('stopForm');
    if (stopForm) {
      var foot = $('recFoot');
      $('recStop').addEventListener('click', function () {
        // 展開的那一週先收起來，確認的字才不會被擠到下面
        recDialog.querySelectorAll('.week.open .week-h').forEach(function (h) { h.click(); });
        foot.hidden = true;
        stopForm.hidden = false;
        $('recKeep').focus();
      });
      $('recKeep').addEventListener('click', function () {
        stopForm.hidden = true;
        foot.hidden = false;
        $('recStop').focus();
      });
      stopForm.addEventListener('submit', function () { $('recStopGo').disabled = true; });
    }

    var cancelForm = $('cancelForm');
    if (cancelForm) {
      // 按兩下才取消，避免誤觸就刪掉
      var cancelBtn = $('recCancel');
      cancelForm.addEventListener('submit', function (e) {
        if (!cancelBtn.dataset.armed) {
          e.preventDefault();
          cancelBtn.dataset.armed = 'true';
          cancelBtn.textContent = '確定取消？';
          return;
        }
        cancelBtn.disabled = true;
      });
    }
  }

  // 點鉛筆，標題換成輸入框
  function setupRename() {
    var rename = $('recRename');
    if (!rename) return;
    var head = $('recHead'), name = $('recRnName'), ok = $('recRnOk'), pen = $('recPen');

    function stop() {
      head.classList.remove('renaming');
      pen.focus();
    }
    pen.addEventListener('click', function () {
      head.classList.add('renaming');
      name.value = name.dataset.name;
      name.focus();
      name.select();
    });
    $('recRnCancel').addEventListener('click', stop);
    name.addEventListener('keydown', function (e) {
      // Esc 只收起改名，不要連紀錄視窗一起關掉
      if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); stop(); }
    });
    rename.addEventListener('submit', function (e) {
      var v = name.value.trim();
      // 沒改就只是收起來；只打空白時清掉，讓瀏覽器跳必填提示
      if (v === name.dataset.name) { e.preventDefault(); stop(); return; }
      if (!v) { e.preventDefault(); name.value = ''; name.reportValidity(); return; }
      ok.disabled = true;
    });
  }

  // 點一列：試完的直接評估（裡面就看得到這輪紀錄），其他的看這輪紀錄
  function openRow(row) {
    if (row.dataset.pending === 'true') openEvaluate(row);
    else openForm(recDialog, row, setupRecord, '現在拿不到紀錄，請重新整理再試一次');
  }

  document.addEventListener('click', function (e) {
    var ev = e.target.closest('[data-evaluate]');
    if (ev && !ev.disabled) {
      if (recDialog.open) recDialog.close();
      openEvaluate(ev);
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
  if (dialog.dataset.show === 'true') open(dialog.dataset.goal);
  if (recDialog.dataset.show === 'true') {
    setupRecord();
    recDialog.showModal();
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
      url.searchParams.delete('idea');
      history.replaceState(history.state, '', url.pathname + url.search + url.hash);
    }
  }
})();
