// Log 頁：手機的圖例開關。篩選是一般連結，不用 JS。
(function () {
  var legendBtn = document.querySelector('.lg-btn');
  var legend = document.getElementById('logLegend');
  legendBtn.addEventListener('click', function () {
    var open = legend.classList.toggle('open');
    legendBtn.setAttribute('aria-expanded', open);
  });
})();
