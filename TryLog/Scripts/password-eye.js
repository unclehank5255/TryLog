// 密碼欄位的眼睛按鈕：頁面上每個密碼欄位都自動加一個，各自切換顯示／隱藏。
(function () {
  function setVisible(input, visible) {
    var start = input.selectionStart, end = input.selectionEnd;
    input.type = visible ? 'text' : 'password';
    // 有些瀏覽器換 type 後游標會跑掉
    input.setSelectionRange(start, end);
    var button = input.nextElementSibling;
    button.setAttribute('aria-label', visible ? '隱藏密碼' : '顯示密碼');
    button.querySelector('use').setAttribute('href', visible ? '#i-eye-off' : '#i-eye');
  }

  function hideAll(root) {
    root.querySelectorAll('.pw-box input[type="text"]').forEach(function (input) { setVisible(input, false); });
  }

  document.querySelectorAll('input[type="password"]').forEach(function (input) {
    var box = document.createElement('div'), button = document.createElement('button');
    box.className = 'pw-box';
    button.type = 'button';
    button.className = 'pw-eye';
    button.setAttribute('aria-label', '顯示密碼');
    button.innerHTML = '<svg aria-hidden="true"><use href="#i-eye" /></svg>';
    // 顯示時就是一般文字欄位，不關掉的話，拼字檢查可能把密碼送到雲端，手機會自動改字
    input.spellcheck = false;
    input.setAttribute('autocapitalize', 'off');
    input.setAttribute('autocorrect', 'off');
    input.before(box);
    box.append(input, button);

    // 不擋的話，焦點會從輸入框跑到按鈕，手機鍵盤也會收起來
    button.addEventListener('mousedown', function (e) { e.preventDefault(); });
    button.addEventListener('click', function () { setVisible(input, input.type === 'password'); });
  });

  // close 不會往上傳，要在捕獲階段接；設定視窗的表單收起來時會 reset
  ['submit', 'reset', 'close'].forEach(function (name) {
    document.addEventListener(name, function (e) { hideAll(e.target); }, true);
  });
})();
