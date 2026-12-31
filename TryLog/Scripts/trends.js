// Trends 頁：月份選單換年份。選月份是一般連結，打開和關閉由 app.js 處理。
(function () {
  var menu = document.getElementById('monthMenu');
  var label = document.getElementById('mpYear');
  var prev = document.getElementById('mpPrev');
  var next = document.getElementById('mpNext');
  var grids = Array.prototype.slice.call(menu.querySelectorAll('.mp-grid'));
  var current = 0;

  function show(index) {
    current = index;
    grids.forEach(function (g, i) { g.hidden = i !== index; });
    label.textContent = grids[index].dataset.year;
    prev.disabled = index === 0;
    next.disabled = index === grids.length - 1;
  }

  function showSelectedYear() {
    show(grids.findIndex(function (g) { return g.dataset.year === menu.dataset.year; }));
  }

  prev.addEventListener('click', function () { show(current - 1); });
  next.addEventListener('click', function () { show(current + 1); });
  // 翻到別年又關掉，下次打開要回到正在看的那一年
  document.querySelector('[data-menu="monthMenu"]').addEventListener('click', showSelectedYear);
  showSelectedYear();
})();

// 月曆：點日期換當日明細、展開沒記錄的目標、放大和刪除照片。
(function () {
  var side = document.getElementById('dayside');
  var cells = Array.prototype.slice.call(document.querySelectorAll('button.d'));
  var dialog = document.getElementById('photoDialog');
  var big = document.getElementById('photoBig');
  var del = document.getElementById('photoDelete');
  var error = document.getElementById('photoError');
  var thumb = null;

  function boxOf(day) { return side.querySelector('.daybox[data-day="' + day + '"]'); }

  function updateFade(scroll) {
    scroll.parentElement.classList.toggle('more-below', scroll.scrollHeight - scroll.scrollTop - scroll.clientHeight > 4);
  }
  function updateOpenFade() {
    var scroll = side.querySelector('.daybox:not([hidden]) .dayscroll');
    if (scroll) updateFade(scroll);
  }

  function setMore(button, open) {
    button.setAttribute('aria-expanded', open);
    button.nextElementSibling.hidden = !open;
  }

  function pick(cell) {
    cells.forEach(function (c) {
      c.classList.toggle('sel', c === cell);
      c.setAttribute('aria-pressed', c === cell);
    });
    var hint = side.querySelector('.dayhint');
    if (hint) hint.hidden = true;
    side.querySelectorAll('.daybox').forEach(function (b) { b.hidden = b.dataset.day !== cell.dataset.day; });
    // 換一天，展開的就收回去，也捲回最上面
    var box = boxOf(cell.dataset.day), more = box.querySelector('.grmore');
    if (more) setMore(more, false);
    box.querySelector('.dayscroll').scrollTop = 0;
    updateOpenFade();
  }

  cells.forEach(function (c) { c.addEventListener('click', function () { if (!c.classList.contains('sel')) pick(c); }); });
  side.querySelectorAll('.dayscroll').forEach(function (s) { s.addEventListener('scroll', function () { updateFade(s); }); });
  addEventListener('resize', updateOpenFade);
  updateOpenFade();

  side.addEventListener('click', function (e) {
    var more = e.target.closest('.grmore');
    if (more) {
      setMore(more, more.getAttribute('aria-expanded') !== 'true');
      updateOpenFade();
      return;
    }
    var t = e.target.closest('.pthumb');
    if (!t) return;
    thumb = t;
    document.getElementById('photoTitle').textContent = t.dataset.title;
    big.src = t.dataset.src;
    big.alt = t.dataset.title;
    error.hidden = true;
    setSure(false);
    dialog.showModal();
  });

  // ---- 刪除要按兩次，第二次才送出 ----
  function setSure(sure) {
    del.classList.toggle('sure', sure);
    del.textContent = sure ? '確定刪除？再按一次' : '刪除照片';
  }

  function sendDelete(goalId, date) {
    var body = new URLSearchParams({ GoalId: goalId, Date: date });
    // 版面的登出表單一定有 token
    body.append('__RequestVerificationToken', document.querySelector('input[name="__RequestVerificationToken"]').value);
    return fetch(side.dataset.deletePhotoUrl, { method: 'POST', body: body, credentials: 'same-origin' }).then(function (res) {
      if (res.status === 204) return;
      if (res.redirected) throw new Error('登入過期了，請重新登入');
      if (res.status === 404) throw new Error('找不到這張照片，請重新整理再看一次');
      throw new Error('沒有刪掉，請再試一次');
    }, function () { throw new Error('連不上網路，請再試一次'); });
  }

  del.addEventListener('click', function () {
    if (!del.classList.contains('sure')) {
      error.hidden = true;
      setSure(true);
      return;
    }
    // 送出後可能先關掉視窗又點開別張，所以記住這次刪的是哪一張
    var target = thumb, box = target.closest('.daybox');
    del.disabled = true;
    sendDelete(target.dataset.goalId, box.dataset.day).then(function () {
      target.remove();
      // 那天沒有別的照片了，月曆格子的相機也要拿掉
      if (!box.querySelector('.pthumb')) {
        var cam = document.querySelector('button.d[data-day="' + box.dataset.day + '"] .cam');
        if (cam) cam.remove();
      }
      if (thumb === target) dialog.close();
      updateOpenFade();
    }, function (err) {
      if (thumb !== target) return;
      setSure(false);
      error.textContent = err.message;
      error.hidden = false;
    }).then(function () { del.disabled = false; });
  });
})();

// 實驗有沒有幫助：選目標、前後翻比較、點方法名稱看全部。
(function () {
  var select = document.getElementById('xsel');
  if (!select) return;    // 還沒評估過方法，卡片是鎖頭

  var goals = Array.prototype.slice.call(document.querySelectorAll('.xgoal'));
  // 每組比較都是新的在前，所以 0 是最新的一組
  function showPair(goal, index) {
    goal.querySelectorAll('.xpair').forEach(function (p, i) { p.hidden = i !== index; });
  }

  select.addEventListener('change', function () {
    goals.forEach(function (g) {
      g.hidden = g.dataset.goalId !== select.value;
      showPair(g, 0);
    });
  });

  goals.forEach(function (goal) {
    goal.addEventListener('click', function (e) {
      var name = e.target.closest('.xname');
      if (name) {
        name.classList.toggle('open');
        return;
      }
      var button = e.target.closest('[data-step]');
      if (!button) return;
      var pairs = Array.prototype.slice.call(goal.querySelectorAll('.xpair'));
      var next = pairs.indexOf(button.closest('.xpair')) + Number(button.dataset.step);
      showPair(goal, next);
      // 按鈕跟著那一組藏起來了，焦點移到新的一組，鍵盤才接得下去
      var target = pairs[next].querySelector('[data-step="' + button.dataset.step + '"]');
      if (target.disabled) target = pairs[next].querySelector('[data-step]:not(:disabled)');
      target.focus({ preventScroll: true });
    });
  });
})();

// 手機分成兩格：選的那個月、你的規律。藏起來的那一格由 trends.css 決定，電腦兩格都看得到。
(function () {
  var grid = document.querySelector('.tr-grid');
  var tabs = Array.prototype.slice.call(document.querySelectorAll('.ttab button'));
  tabs.forEach(function (tab) {
    tab.addEventListener('click', function () {
      grid.dataset.half = tab.dataset.tab;
      tabs.forEach(function (t) {
        t.classList.toggle('on', t === tab);
        t.setAttribute('aria-pressed', t === tab);
      });
    });
  });
})();
