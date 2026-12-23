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
