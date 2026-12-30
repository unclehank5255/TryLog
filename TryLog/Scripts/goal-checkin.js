// Goal 頁打卡：點格子記結果、補記用的選單、底部心得欄自動儲存和照片，還有橫幅上的「＋」和心情列。
// 能不能記由後端決定（格子上的 data-lock），這裡只負責操作；存完用後端回傳的那一列整列換掉。
(function () {
  var week = document.querySelector('.week[data-checkin-url]');
  var dock = document.getElementById('dock');

  var $ = function (id) { return document.getElementById(id); };
  var pop = $('checkPop'), moodPop = $('moodPop'), note = $('dockNote'), saved = $('dockSaved');
  var token = document.querySelector('input[name="__RequestVerificationToken"]').value;
  var MARK = { Done: '✓', Missed: '×', Skipped: '—' };
  var LABEL = { Done: '做到了', Missed: '沒做到', Skipped: '跳過' };
  var WEEKDAY = ['日', '一', '二', '三', '四', '五', '六'];
  var HINT_KEY = 'tl-goal-hint';

  var selected = null;   // { goalId, date }：底部欄正在寫的那一格
  var popFor = null;     // 選單是開給哪一格的
  var moodFor = null;    // 心情選單是開給哪一天的（按鈕）
  var uploading = null;  // 正在上傳照片的那一格；一次只傳一張
  var blocked = null;    // { key, text }：照片沒傳成功的原因，只在那一格顯示
  var photoFor = null;   // 放大視窗正在看哪一格的照片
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

  function post(url, data) {
    var body = new URLSearchParams(data);
    body.append('__RequestVerificationToken', token);
    return send(url, body, true);
  }

  // 一次只送一個請求：同一格的打卡、心得、照片照順序存，第二個才不會撞到唯一索引
  // keepalive 讓離開頁面時還沒送完的心得照樣送出，但它限制 64 KB，照片不能用
  function send(url, body, keepalive) {
    var run = function () {
      return fetch(url, { method: 'POST', body: body, credentials: 'same-origin', keepalive: keepalive }).then(function (res) {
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
    // 還沒有目標時沒有格子可以點，提示也不用出現
    dock.hidden = !selected && (hintOff || !week.querySelector('.cell'));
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
    renderPhoto(cell);
  }

  function select(key, focusNote) {
    if (!same(key, selected)) { flushNote(); saved.textContent = ''; blocked = null; }
    selected = key;
    renderDock();
    // 手機打卡後不自動聚焦，鍵盤才不會自己跳出來
    if (focusNote && matchMedia('(hover: hover)').matches) note.focus();
  }

  function closeDock() {
    flushNote();
    selected = null;
    blocked = null;
    saved.textContent = '';
    renderDock();
  }

  // 後端回傳整列的 HTML，整列換掉；還沒送出的心得要補回新的格子上
  function replaceRow(key, html) {
    var holder = document.createElement('tbody');
    holder.innerHTML = html.trim();
    rowOf(key).replaceWith(holder.firstElementChild);
    var cell = noteDraft && cellOf(noteDraft.key);
    if (cell) cell.dataset.note = noteDraft.value;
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
  function checkIn(key, status, isFromHero) {
    flushNote();
    var cell = cellOf(key);
    if (cell) cell.classList.add('busy');
    post(week.dataset.checkinUrl, { GoalId: key.goalId, Date: key.date, Status: status }).then(function (html) {
      // 在看上一週時，表格裡沒有今天這一格，只換橫幅
      if (cell) replaceRow(key, html);
      refreshHero(isFromHero && status ? key.goalId : null);
      var now = cellOf(key);
      // 清除今天的結果就收起底部欄；過去的格子、或還有心得和照片的留著
      if (!status && now && now.classList.contains('now') && !now.dataset.note && !now.dataset.photo) { if (same(key, selected)) closeDock(); return; }
      select(key, !!status);
    }, function (err) {
      var c = cellOf(key);
      if (c) c.classList.remove('busy');
      var row = document.querySelector('.hero-row.busy');
      if (row) row.classList.remove('busy');
      toast(err.message);
    });
  }

  // ---- 照片 ----
  var CANT_OPEN = '這個檔案打不開，請換一張 JPG 或 PNG 照片';

  function photoUrl(key, version) {
    return week.dataset.photoUrl + '?goalId=' + encodeURIComponent(key.goalId) + '&date=' + key.date + '&v=' + encodeURIComponent(version);
  }

  // 相機按鈕、檢查中、縮圖三選一
  function renderPhoto(cell) {
    var busy = same(uploading, selected), version = cell.dataset.photo;
    $('dockCam').hidden = busy || !!version;
    $('dockChecking').hidden = !busy;
    $('dockPic').hidden = busy || !version;
    if (version && !busy) $('dockPic').style.backgroundImage = 'url("' + photoUrl(selected, version) + '")';
    var box = $('dockBlocked'), show = !!blocked && same(blocked.key, selected);
    box.hidden = !show;
    box.textContent = show ? blocked.text : '';
  }

  // 先在瀏覽器縮到長邊 1280px 再傳：手機照片常超過 4 MB，伺服器收不下，傳得也慢
  function shrink(file) {
    return new Promise(function (resolve, reject) {
      var img = new Image(), url = URL.createObjectURL(file);
      img.onload = function () {
        URL.revokeObjectURL(url);
        var scale = Math.min(1, 1280 / Math.max(img.naturalWidth, img.naturalHeight));
        var canvas = document.createElement('canvas');
        canvas.width = Math.max(1, Math.round(img.naturalWidth * scale));
        canvas.height = Math.max(1, Math.round(img.naturalHeight * scale));
        var ctx = canvas.getContext('2d');
        // PNG 的透明背景轉 JPEG 會變黑，先鋪白
        ctx.fillStyle = '#fff';
        ctx.fillRect(0, 0, canvas.width, canvas.height);
        ctx.drawImage(img, 0, 0, canvas.width, canvas.height);
        canvas.toBlob(function (blob) { if (blob) resolve(blob); else reject(new Error(CANT_OPEN)); }, 'image/jpeg', 0.85);
      };
      img.onerror = function () { URL.revokeObjectURL(url); reject(new Error(CANT_OPEN)); };
      img.src = url;
    });
  }

  function upload(key, file) {
    flushNote();
    uploading = key;
    blocked = null;
    renderDock();
    shrink(file).then(function (blob) {
      var body = new FormData();
      body.append('GoalId', key.goalId);
      body.append('Date', key.date);
      body.append('photo', blob, 'photo.jpg');
      body.append('__RequestVerificationToken', token);
      return send(week.dataset.uploadUrl, body, false);
    }).then(function (html) {
      replaceRow(key, html);
    }, function (err) {
      blocked = { key: key, text: err.message };
    }).then(function () {
      uploading = null;
      renderDock();
    });
  }

  $('dockCam').addEventListener('click', function () {
    if (selected && !uploading) $('dockFile').click();
  });
  $('dockFile').addEventListener('change', function () {
    var file = this.files[0];
    // 清掉才能再選同一個檔案
    this.value = '';
    if (file && selected && !uploading) upload(selected, file);
  });

  $('dockPic').addEventListener('click', function () {
    var cell = selected && cellOf(selected);
    if (!cell || !cell.dataset.photo) return;
    photoFor = selected;
    $('photoTitle').textContent = cell.closest('tr').dataset.goalName + '・' + dateText(selected.date);
    $('photoImg').src = photoUrl(selected, cell.dataset.photo);
    var del = $('photoDelete');
    del.classList.remove('sure');
    del.textContent = '刪除照片';
    $('photoDialog').showModal();
  });

  // 刪除要按兩次：第一次變紅問「確定刪除？」
  $('photoDelete').addEventListener('click', function () {
    if (!this.classList.contains('sure')) {
      this.classList.add('sure');
      this.textContent = '確定刪除？再按一次';
      return;
    }
    var key = photoFor;
    $('photoDialog').close();
    post(week.dataset.deletePhotoUrl, { GoalId: key.goalId, Date: key.date }).then(function (html) {
      replaceRow(key, html);
      renderDock();
    }, function (err) { toast(err.message); });
  });

  // ---- 選單 ----
  function hidePop() {
    pop.hidden = true;
    pop.classList.remove('beside');
    if (heroFor) heroFor.classList.remove('sel');
    popFor = null;
    heroFor = null;
  }

  function openPop(cell) {
    hideMoodPop();
    hidePop();
    popFor = keyOf(cell);
    var rest = cell.dataset.rest === 'true';
    pop.querySelectorAll('[data-status="Missed"], [data-status="Skipped"]').forEach(function (b) { b.hidden = rest; });
    place(pop, cell);
  }

  function place(menu, anchor) {
    menu.hidden = false;
    var r = anchor.getBoundingClientRect(), w = menu.offsetWidth, h = menu.offsetHeight;
    var vw = document.documentElement.clientWidth;
    var left = Math.min(Math.max(8, r.left + r.width / 2 - w / 2), Math.max(8, vw - w - 8));
    // 底部欄或手機分頁列會蓋住下面，放不下就改放格子上方
    var bottom = innerHeight;
    [dock, document.querySelector('.tabbar')].forEach(function (el) {
      if (el && !el.hidden && getComputedStyle(el).display !== 'none') bottom = Math.min(bottom, el.getBoundingClientRect().top);
    });
    var below = r.bottom + 8 + h <= bottom - 8;
    menu.style.left = left + 'px';
    menu.style.top = (below ? r.bottom + 8 : r.top - h - 8) + 'px';
    menu.querySelector('button:not([hidden])').focus({ preventScroll: true });
  }

  pop.addEventListener('click', function (e) {
    var b = e.target.closest('button');
    if (!b || !popFor) return;
    var key = popFor, isFromHero = !!heroFor;
    hidePop();
    checkIn(key, b.dataset.status, isFromHero);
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

  document.addEventListener('click', function (e) {
    if (!pop.hidden && !pop.contains(e.target)) hidePop();
    if (!moodPop.hidden && !moodPop.contains(e.target)) hideMoodPop();
  });
  addEventListener('scroll', function () { hidePop(); hideMoodPop(); }, { passive: true });
  addEventListener('resize', function () { hidePop(); hideMoodPop(); });
  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape' || document.querySelector('dialog[open]')) return;
    if (!pop.hidden) { var opener = heroFor || cellOf(popFor); hidePop(); if (opener) opener.focus(); }
    else if (!moodPop.hidden) { var day = moodFor; hideMoodPop(); if (day) day.focus(); }
    else if (selected) closeDock();
  });

  $('dockClose').addEventListener('click', closeDock);
  $('dockHintClose').addEventListener('click', function () {
    try { localStorage.setItem(HINT_KEY, 'off'); } catch (e) { }
    renderDock();
  });
  // ---- 橫幅 ----
  var heroLoadedAt = Date.now();
  var heroFor = null;   // 選單是從橫幅哪一列打開的

  // 打卡後整塊換掉，剩幾個和擺爛獸的表情都由後端算；排進佇列，才會拿到這次打卡之後的結果
  // justRecorded：剛在橫幅上記的目標，留在列表裡才能再按一次改掉
  function refreshHero(justRecorded) {
    var url = week.dataset.heroUrl + (justRecorded ? '?justRecordedGoalId=' + encodeURIComponent(justRecorded) : '');
    var run = function () {
      return fetch(url, { credentials: 'same-origin', cache: 'no-store' }).then(function (res) {
        if (!res.ok || res.redirected) return;
        return res.text().then(function (html) {
          $('hero').outerHTML = html.trim();
          heroLoadedAt = Date.now();
        });
      });
    };
    queue = queue.then(run, run).catch(function () { });
  }

  // 快到提醒時間會換表情，過了午夜整頁都要換；時間用使用者時區，從後端給的那一刻接著算
  function checkTime() {
    var hero = $('hero');
    var now = +hero.dataset.now + Math.floor((Date.now() - heroLoadedAt) / 60000);
    if (now >= 24 * 60) { reloadForNewDay(); return; }
    if (hero.dataset.refreshAt && now >= +hero.dataset.refreshAt) refreshHero();
  }
  setInterval(checkTime, 60000);
  // 手機鎖屏或切到別的分頁時計時器會被延後，切回來馬上檢查
  document.addEventListener('visibilitychange', function () {
    if (!document.hidden) checkTime();
  });

  // 「＋」按一下就是做到；記過的再按一次才開選單
  document.addEventListener('click', function (e) {
    var row = e.target.closest('button.hero-row');
    if (!row || row.classList.contains('busy')) return;
    e.stopPropagation();
    var key = { goalId: row.dataset.goalId, date: $('hero').dataset.today };
    if (!row.dataset.status) {
      row.classList.add('busy');
      hidePop();
      checkIn(key, 'Done', true);
      return;
    }
    var wasOpen = heroFor === row;
    hidePop();
    if (!wasOpen) openHeroPop(row, key);
  }, true);

  // 選單固定在那幾列的左邊，換一列時只有箭頭移動
  function openHeroPop(row, key) {
    hideMoodPop();
    popFor = key;
    heroFor = row;
    row.classList.add('sel');
    pop.classList.add('beside');
    pop.hidden = false;
    pop.querySelectorAll('button').forEach(function (b) {
      b.hidden = false;
      b.setAttribute('aria-current', b.dataset.status === row.dataset.status);
    });
    var r = row.getBoundingClientRect(), top = Math.max(8, $('hero').getBoundingClientRect().top + 9);
    pop.style.left = r.left - 12 - pop.offsetWidth + 'px';
    pop.style.top = top + 'px';
    pop.style.setProperty('--arrow-y', r.top + r.height / 2 - top + 'px');
    pop.querySelector('[aria-current="true"]').focus({ preventScroll: true });
  }

  // 頁面從前一天開到過了午夜，整頁的「今天」都變了（橫幅、表格、補記範圍），直接重新整理
  function reloadForNewDay() {
    // 正在傳照片、心得還沒存、或開著視窗（例如填到一半的編輯目標）時先不動，下一次檢查再說
    if (noteDraft) { flushNote(); return; }
    if (uploading || document.querySelector('dialog[open]')) return;
    location.reload();
  }

  // ---- 心情 ----
  function hideMoodPop() { moodPop.hidden = true; moodFor = null; }

  week.addEventListener('click', function (e) {
    var b = e.target.closest('.mood-row button[data-date]');
    if (!b) return;
    e.stopPropagation();
    hidePop();
    if (b.dataset.lock) { hideMoodPop(); toast(b.dataset.lock); return; }
    if (moodFor === b) { hideMoodPop(); return; }
    place(moodPop, b);
    moodFor = b;
  });

  moodPop.addEventListener('click', function (e) {
    var face = e.target.closest('button[data-mood]');
    if (!face || !moodFor) return;
    // 先記下是哪一天再關選單，關選單會清掉 moodFor
    var target = moodFor, date = target.dataset.date, mood = face.dataset.mood, label = face.textContent.trim();
    hideMoodPop();
    post(week.dataset.moodUrl, { Date: date, Mood: mood }).then(function () {
      var b = document.createElement('button');
      b.type = 'button';
      b.className = 'mood m' + mood;
      b.dataset.date = date;
      b.title = label;
      b.setAttribute('aria-label', dateText(date).replace(/（.）/, '') + ' 心情：' + label);
      b.innerHTML = '<svg aria-hidden="true"><use href="#m-' + mood + '" /></svg>';
      target.replaceWith(b);
    }, function (err) { toast(err.message); });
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
