// Log 頁：第一層手機的圖例開關、第二層的詳細視窗。篩選是一般連結，不用 JS。
(function () {
  // ---- 第一層：手機的圖例開關 ----
  var legendBtn = document.querySelector('.lg-btn');
  var legend = document.getElementById('logLegend');
  if (legendBtn && legend) {
    legendBtn.addEventListener('click', function () {
      var open = legend.classList.toggle('open');
      legendBtn.setAttribute('aria-expanded', open);
    });
  }

  // ---- 第二層：手機「⋯」選單的匯出會開新分頁，回來時選單不要還開著 ----
  var exportLink = document.querySelector('#logMenu a');
  if (exportLink) {
    exportLink.addEventListener('click', function () {
      document.getElementById('logMenu').hidden = true;
      document.querySelector('[data-menu="logMenu"]').setAttribute('aria-expanded', 'false');
    });
  }

  // ---- 第二層：點「評估完」的一列，打開詳細視窗 ----
  var dialog = document.getElementById('detailDialog');
  if (!dialog) return;
  var loading = 0;
  var lastRow = null;

  function message(text) {
    return '<div class="dlg-head"><div><h3 id="detTitle">詳細紀錄</h3></div>' +
      '<button type="button" class="dlg-x" data-close aria-label="關閉"><svg class="ic" aria-hidden="true"><use href="#i-close" /></svg></button></div>' +
      '<div class="dlg-body"><p class="rec-msg">' + text + '</p></div>';
  }

  // 內容跟後端拿（每天的紀錄、照片）；連點兩列時只放最後一次的結果
  function openDetail(row) {
    var no = ++loading;
    lastRow = row;
    dialog.innerHTML = message('載入中…');
    dialog.showModal();
    fetch(row.dataset.detailUrl, { credentials: 'same-origin' })
      .then(function (res) {
        if (!res.ok) throw new Error(res.status);
        return res.text();
      })
      .then(function (html) {
        if (no !== loading) return;
        dialog.innerHTML = html;
        dialog.scrollTop = 0;
        // 原本有焦點的「載入中」關閉鈕被換掉了，焦點要放回視窗裡，鍵盤才接得下去
        dialog.querySelector('.dlg-x').focus();
      })
      .catch(function () { if (no === loading) dialog.innerHTML = message('現在拿不到紀錄，請重新整理再試一次'); });
  }

  document.addEventListener('click', function (e) {
    var row = e.target.closest('[data-detail-url]');
    if (row) openDetail(row);
  });

  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Enter' && e.key !== ' ') return;
    var row = e.target.closest && e.target.closest('[data-detail-url]');
    if (row && e.target === row) { e.preventDefault(); openDetail(row); }
  });

  // 點視窗外面也能關（跟 Try 一樣）；關掉後回到原本那一列，鍵盤使用者才不會迷路
  dialog.addEventListener('click', function (e) { if (e.target === dialog) dialog.close(); });
  // close 事件會晚一點才觸發，關掉馬上又打開時視窗已經是開的，這時不能把焦點搶走
  dialog.addEventListener('close', function () {
    if (!dialog.open && lastRow) lastRow.focus();
  });
})();
