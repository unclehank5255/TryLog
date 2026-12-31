// 登入、註冊、Google 登入：送出後按鈕顯示「處理中…」並鎖住整組，資料庫剛醒來要等時才不會連按。
(function () {
  var forms = document.querySelectorAll('form[data-submit-once]');

  function setBusy(busy) {
    document.body.classList.toggle('is-busy', busy);
    forms.forEach(function (form) {
      var button = form.querySelector('.btn');
      if (!button) return;
      if (busy) button.dataset.label = button.textContent;
      button.disabled = busy;
      // 擺爛獸正在吃按鈕，牠會自己說「註冊中」
      if (busy && form.classList.contains('is-eating')) return;
      button.textContent = busy ? '處理中…' : button.dataset.label;
    });
  }

  forms.forEach(function (form) {
    form.addEventListener('submit', function (e) {
      if (document.body.classList.contains('is-busy')) { e.preventDefault(); return; }
      setBusy(true);
    });
  });

  // 按上一頁回來時，瀏覽器可能直接還原整頁，按鈕會一直鎖著
  window.addEventListener('pageshow', function (e) {
    if (e.persisted && document.body.classList.contains('is-busy')) setBusy(false);
  });
})();
