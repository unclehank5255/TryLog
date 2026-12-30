// 每日紀錄（Views/Shared/_RecordDays）的展開收合、照片放大和刪除：Try、Log 兩頁共用
(function () {
  // 刪掉一天的照片；失敗時丟出給使用者看的訊息
  function deletePhoto(url, goalId, date) {
    var body = new URLSearchParams({ GoalId: goalId, Date: date });
    // 版面的登出表單一定有 token，Log 頁沒有別的表單也拿得到
    body.append('__RequestVerificationToken', document.querySelector('input[name="__RequestVerificationToken"]').value);
    return fetch(url, { method: 'POST', body: body, credentials: 'same-origin' }).then(function (res) {
      if (res.status === 204) return;
      // 登入過期會被轉到登入頁；不自動重新整理，不然填到一半的評估會不見
      if (res.redirected) throw new Error('登入過期了，請重新登入');
      if (res.status === 404) throw new Error('找不到這張照片，請重新整理再看一次');
      return res.text().then(function (text) {
        var plain = (res.headers.get('Content-Type') || '').indexOf('text/plain') === 0;
        throw new Error(plain && text ? text : '沒有刪掉，請再試一次');
      });
    }, function () { throw new Error('連不上網路，請再試一次'); });
  }

  // 刪除要按兩次（跟 Goal 頁一樣）：第一次變紅並提醒無法復原，第二次才送出
  function askDelete(del) {
    var big = del.closest('.phbig'), recs = del.closest('.recs, .days');
    var thumb = big.previousElementSibling.querySelector('.thumb');
    var hint = big.querySelector('.phhint'), error = big.querySelector('.error');

    function setSure(sure) {
      del.classList.toggle('sure', sure);
      del.textContent = sure ? '確定刪除？再按一次' : '刪除照片';
      hint.textContent = sure ? '刪掉後無法復原' : '只能刪除，不能換';
    }
    // 縮圖和收起也要鎖，不然送出時收起再打開，又會有一顆可以按的刪除
    function setBusy(busy) {
      [del, thumb, big.querySelector('.phx')].forEach(function (b) { b.disabled = busy; });
    }

    if (!del.classList.contains('sure')) {
      error.hidden = true;
      setSure(true);
      return;
    }
    setBusy(true);
    deletePhoto(recs.dataset.deletePhotoUrl, recs.dataset.goalId, thumb.dataset.date).then(function () {
      // 按鈕要被移除了，焦點先移到那一週的標題（評估視窗沒有分週，移到「收起」），鍵盤才接得下去
      var week = big.closest('.wk, .week');
      var head = week ? week.querySelector('.wk-h, .week-h') : document.getElementById('evDays');
      if (big.contains(document.activeElement) || document.activeElement === document.body) head.focus({ preventScroll: true });
      // 留一個空的 div，那一列的格子才不會跑掉
      thumb.replaceWith(document.createElement('div'));
      big.remove();
    }, function (err) {
      setBusy(false);
      setSure(false);
      error.textContent = err.message;
      error.hidden = false;
    });
  }

  // 每日紀錄（_RecordDays）：整塊、每一週都能展開收合，點縮圖在那一天下面放大照片
  // Try 的評估、這輪紀錄視窗和 Log 的詳細視窗都有，內容每次打開都會換掉，所以掛在 document
  document.addEventListener('click', function (e) {
    if (!e.target.closest('.recs, .days, .week')) return;
    var h = e.target.closest('.recs-h, .wk-h, .week-h');
    if (h) {
      var box = h.parentElement;
      box.classList.toggle('open');
      h.setAttribute('aria-expanded', box.classList.contains('open'));
      return;
    }
    var close = e.target.closest('.phx');
    if (close) {
      var big = close.closest('.phbig');
      big.previousElementSibling.querySelector('.thumb').setAttribute('aria-expanded', 'false');
      big.remove();
      return;
    }
    var del = e.target.closest('.phdel');
    if (del) {
      if (!del.disabled) askDelete(del);
      return;
    }
    var t = e.target.closest('.thumb');
    if (!t || t.disabled) return;
    var row = t.closest('.day');
    var next = row.nextElementSibling;
    if (next && next.classList.contains('phbig')) {
      next.remove();
      t.setAttribute('aria-expanded', 'false');
      return;
    }
    var div = document.createElement(row.tagName);
    div.className = 'phbig';
    div.innerHTML = '<img alt=""><div class="phrow"><button type="button" class="btn phdel">刪除照片</button><small class="phhint">只能刪除，不能換</small>' +
      '<button type="button" class="btn phx">收起照片</button></div><p class="error" role="alert" hidden></p>';
    div.querySelector('img').src = t.dataset.src;
    div.querySelector('img').alt = t.getAttribute('aria-label').replace('放大 ', '');
    row.after(div);
    t.setAttribute('aria-expanded', 'true');
  });
})();
