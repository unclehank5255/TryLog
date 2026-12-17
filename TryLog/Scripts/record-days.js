// 每日紀錄（Views/Shared/_RecordDays）的展開收合和照片放大：Try、Log 兩頁共用
(function () {
  // 每日紀錄（_RecordDays）：整塊、每一週都能展開收合，點縮圖在那一天下面放大照片
  // Try 的評估、這輪紀錄視窗和 Log 的詳細視窗都有，內容每次打開都會換掉，所以掛在 document
  document.addEventListener('click', function (e) {
    if (!e.target.closest('.recs')) return;
    var h = e.target.closest('.recs-h, .wk-h');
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
    var t = e.target.closest('.thumb');
    if (!t) return;
    var row = t.closest('.day');
    var next = row.nextElementSibling;
    if (next && next.classList.contains('phbig')) {
      next.remove();
      t.setAttribute('aria-expanded', 'false');
      return;
    }
    var div = document.createElement('div');
    div.className = 'phbig';
    div.innerHTML = '<img alt=""><button type="button" class="btn phx">收起照片</button>';
    div.querySelector('img').src = t.dataset.src;
    div.querySelector('img').alt = t.getAttribute('aria-label').replace('放大 ', '');
    row.after(div);
    t.setAttribute('aria-expanded', 'true');
  });
})();
