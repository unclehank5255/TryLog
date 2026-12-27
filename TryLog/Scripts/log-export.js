// 匯出報告：勾選框顯示或藏起每日紀錄，藏起來時列印也不會印。
(function () {
  var box = document.getElementById('showDays');
  var days = document.getElementById('days');
  if (!box || !days) return;
  box.addEventListener('change', function () { days.hidden = !box.checked; });
  document.getElementById('printReport').addEventListener('click', function () { window.print(); });
})();
