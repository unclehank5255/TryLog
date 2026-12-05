// Goal 頁打卡：點格子記結果、補記用的選單、底部心得欄自動儲存。
// 能不能記由後端決定（格子上的 data-lock），這裡只負責操作；存完用後端回傳的那一列整列換掉。
(function () {
  var week = document.querySelector('.week[data-checkin-url]');
  var dock = document.getElementById('dock');
  if (!week || !dock) return;

  var $ = function (id) { return document.getElementById(id); };
  var pop = $('checkPop'), note = $('dockNote'), saved = $('dockSaved');
  var token = document.querySelector('input[name="__RequestVerificationToken"]').value;
  var MARK = { Done: '✓', Missed: '×', Skipped: '—' };
  var LABEL = { Done: '做到了', Missed: '沒做到', Skipped: '跳過' };
  var WEEKDAY = ['日', '一', '二', '三', '四', '五', '六'];
  var HINT_KEY = 'tl-goal-hint';

  var selected = null;   // { goalId, date }：底部欄正在寫的那一格
  var popFor = null;     // 選單是開給哪一格的
  var queue = Promise.resolve();
  var noteTimer = null, noteDraft = null;

  function rowOf(key) { return week.querySelector('tr[data-goal-id="' + key.goalId + '"]'); }
  function cellOf(key) { var tr = rowOf(key); return tr && tr.querySelector('.cell[data-date="' + key.date + '"]'); }
  function keyOf(cell) { return { goalId: cell.closest('tr').dataset.goalId, date: cell.dataset.date }; }
  function same(a, b) { return a && b && a.goalId === b.goalId && a.date === b.date; }

  function toast(text) {
    var old = document.querySelector('.toast');
    if (old) old.remove();
    var t = document.createElement('div');
    t.className = 'toast';
    t.setAttribute('role', 'status');
    t.textContent = text;
    document.body.appendChild(t);
    setTimeout(function () { t.remove(); }, 2800);
  }

  // 一次只送一個請求：同一格的打卡和心得照順序存，第二個才不會撞到唯一索引
  function post(url, data) {
    var body = new URLSearchParams(data);
    body.append('__RequestVerificationToken', token);
    var run = function () {
      return fetch(url, { method: 'POST', body: body, credentials: 'same-origin', keepalive: true }).then(function (res) {
        // 登入過期時會被轉到登入頁，重新整理讓使用者重新登入
        if (res.redirected) { location.reload(); throw new Error('請重新登入'); }
        return res.text().then(function (text) {
          var plain = (res.headers.get('Content-Type') || '').indexOf('text/plain') === 0;
          if (!res.ok) throw new Error(plain && text ? text : '沒有存到，請再試一次');
          return text;
        });
      });
    };
    var p = queue.then(run, run);
    queue = p.catch(function () { });
    return p;
  }

  function dateText(iso) {
    var p = iso.split('-').map(Number), d = new Date(p[0], p[1] - 1, p[2]);
    return p[1] + '/' + p[2] + '（' + WEEKDAY[d.getDay()] + '）';
  }

  // ---- 底部欄 ----
  function renderDock() {
    week.querySelectorAll('.cell.sel').forEach(function (c) { c.classList.remove('sel'); });
    var cell = selected && cellOf(selected);
    if (!cell) selected = null;
    var hintOff = false;
    try { hintOff = localStorage.getItem(HINT_KEY) === 'off'; } catch (e) { }
    $('dockHint').hidden = !!selected;
    $('dockSel').hidden = !selected;
    dock.hidden = !selected && hintOff;
    if (!selected) return;

    cell.classList.add('sel');
    var status = cell.dataset.status || '', mark = $('dockMark');
    $('dockName').textContent = cell.closest('tr').dataset.goalName;
    mark.textContent = MARK[status] || '';
    mark.className = 'r ' + status.toLowerCase();
    mark.hidden = !status;
    $('dockWhen').textContent = dateText(cell.dataset.date) + (LABEL[status] || '還沒記錄');
    var isToday = cell.classList.contains('now');
    note.placeholder = '心得（選填）：' + (isToday ? '今天' : '這天') + '發生了什麼？';
    if (!noteDraft || !same(noteDraft.key, selected)) note.value = cell.dataset.note || '';
  }

  function select(key, focusNote) {
    if (!same(key, selected)) { flushNote(); saved.textContent = ''; }
    selected = key;
    renderDock();
    // 手機打卡後不自動聚焦，鍵盤才不會自己跳出來
    if (focusNote && matchMedia('(hover: hover)').matches) note.focus();
  }

  function closeDock() {
    flushNote();
    selected = null;
    saved.textContent = '';
    renderDock();
  }

  // ---- 心得自動儲存 ----
  note.addEventListener('input', function () {
    var cell = cellOf(selected);
    if (!cell) return;
    cell.dataset.note = note.value;
    noteDraft = { key: selected, value: note.value };
    saved.textContent = '儲存中…';
    clearTimeout(noteTimer);
    noteTimer = setTimeout(flushNote, 600);
  });

  function flushNote() {
    clearTimeout(noteTimer);
    if (!noteDraft) return;
    var draft = noteDraft;
    noteDraft = null;
    post(week.dataset.noteUrl, { GoalId: draft.key.goalId, Date: draft.key.date, Note: draft.value }).then(function () {
      if (same(draft.key, selected) && !noteDraft) saved.textContent = '✓ 已自動儲存';
    }, function (err) {
      if (same(draft.key, selected)) saved.textContent = '沒有存到';
      toast(err.message);
    });
  }

  // ---- 打卡 ----
  function checkIn(key, status) {
    flushNote();
    var cell = cellOf(key);
    if (cell) cell.classList.add('busy');
    post(week.dataset.checkinUrl, { GoalId: key.goalId, Date: key.date, Status: status }).then(function (html) {
      var holder = document.createElement('tbody');
      holder.innerHTML = html.trim();
      rowOf(key).replaceWith(holder.firstElementChild);
      var now = cellOf(key);
      // 清除今天的結果就收起底部欄；過去的格子留著，還可以寫心得
      if (!status && now && now.classList.contains('now') && !now.dataset.note) { if (same(key, selected)) closeDock(); return; }
      select(key, !!status);
    }, function (err) {
      var c = cellOf(key);
      if (c) c.classList.remove('busy');
      toast(err.message);
    });
  }

  // ---- 選單 ----
  function hidePop() { pop.hidden = true; popFor = null; }

  function openPop(cell) {
    popFor = keyOf(cell);
    var rest = cell.dataset.rest === 'true';
    pop.querySelectorAll('[data-status="Missed"], [data-status="Skipped"]').forEach(function (b) { b.hidden = rest; });
    pop.hidden = false;
    var r = cell.getBoundingClientRect(), w = pop.offsetWidth, h = pop.offsetHeight;
    var vw = document.documentElement.clientWidth;
    var left = Math.min(Math.max(8, r.left + r.width / 2 - w / 2), Math.max(8, vw - w - 8));
    // 底部欄或手機分頁列會蓋住下面，放不下就改放格子上方
    var bottom = innerHeight;
    [dock, document.querySelector('.tabbar')].forEach(function (el) {
      if (el && !el.hidden && getComputedStyle(el).display !== 'none') bottom = Math.min(bottom, el.getBoundingClientRect().top);
    });
    var below = r.bottom + 8 + h <= bottom - 8;
    pop.style.left = left + 'px';
    pop.style.top = (below ? r.bottom + 8 : r.top - h - 8) + 'px';
    pop.querySelector('button:not([hidden])').focus({ preventScroll: true });
  }

  pop.addEventListener('click', function (e) {
    var b = e.target.closest('button');
    if (!b || !popFor) return;
    var key = popFor;
    hidePop();
    checkIn(key, b.dataset.status);
  });

  week.addEventListener('click', function (e) {
    var cell = e.target.closest('.cell[data-date]');
    if (!cell) return;
    e.stopPropagation();
    if (cell.classList.contains('busy')) return;
    if (cell.dataset.lock) { hidePop(); toast(cell.dataset.lock); return; }

    var key = keyOf(cell);
    if (cell.classList.contains('now') && !cell.dataset.status) {
      hidePop();
      checkIn(key, 'Done');
      return;
    }
    if (cell.dataset.pending && !cell.dataset.status) {
      toast('這天屬於「' + cell.dataset.pending + '」（待評估）。補完再去評估，數字才會算進去');
    }
    select(key, false);
    openPop(cellOf(key));
  });

  week.addEventListener('keydown', function (e) {
    var cell = e.target.closest('.cell[data-date]');
    if (cell && (e.key === 'Enter' || e.key === ' ')) { e.preventDefault(); cell.click(); }
  });

  document.addEventListener('click', function (e) { if (!pop.hidden && !pop.contains(e.target)) hidePop(); });
  addEventListener('scroll', hidePop, { passive: true });
  addEventListener('resize', hidePop);
  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape' || document.querySelector('dialog[open]')) return;
    if (!pop.hidden) { var key = popFor; hidePop(); var c = key && cellOf(key); if (c) c.focus(); }
    else if (selected) closeDock();
  });

  $('dockClose').addEventListener('click', closeDock);
  $('dockHintClose').addEventListener('click', function () {
    try { localStorage.setItem(HINT_KEY, 'off'); } catch (e) { }
    renderDock();
  });
  // 關掉或離開頁面前，還沒送出的心得先送
  addEventListener('pagehide', flushNote);

  // 手機的底部欄要放在分頁列上面，分頁列高度含 iPhone 底部安全區，用量的最準
  function measureTabbar() {
    var bar = document.querySelector('.tabbar');
    var h = bar && getComputedStyle(bar).display !== 'none' ? bar.offsetHeight : 0;
    document.documentElement.style.setProperty('--tabbar-h', h + 'px');
  }
  addEventListener('resize', measureTabbar);
  measureTabbar();
  renderDock();
})();
