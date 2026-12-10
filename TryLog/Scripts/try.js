// Try 頁：手機圖例開關、底部提示關掉後不再出現。
(function () {
  var HINT_KEY = 'tl-try-hint';

  var legendBtn = document.querySelector('.lg-btn');
  var legend = document.getElementById('tryLegend');
  legendBtn.addEventListener('click', function () {
    var open = legend.classList.toggle('open');
    legendBtn.setAttribute('aria-expanded', open);
  });

  var hint = document.getElementById('tryHint');
  if (hint) {
    var off = false;
    try { off = localStorage.getItem(HINT_KEY) === 'off'; } catch (e) { }
    hint.hidden = off;
    hint.querySelector('.hint-x').addEventListener('click', function () {
      try { localStorage.setItem(HINT_KEY, 'off'); } catch (e) { }
      hint.hidden = true;
    });
  }
})();
