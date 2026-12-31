// 擺爛獸：打開頁面隨機說一句，戳一下換下一句；電腦上眼睛會跟著滑鼠。
(function () {
  var MAX_MOVE = 11;   // 再多眼珠會跑出眼白

  function linesOf(monster) { return monster.dataset.lines.split('|'); }

  function sayBox(monster) {
    var box = monster.closest('[data-monster-box]');
    return box && box.querySelector('[data-say]');
  }

  // 沒有台詞的，Razor 會輸出 data-lines=""，不排除會把對話框清空
  document.querySelectorAll('.mon[data-lines]:not([data-lines=""])').forEach(function (monster) {
    var say = sayBox(monster), lines = linesOf(monster);
    if (say) say.textContent = lines[Math.floor(Math.random() * lines.length)];
  });

  // 說的是數據時有好幾塊，一次顯示一塊
  function showFact(facts, index) {
    facts.forEach(function (fact, i) { fact.hidden = i !== index; });
  }
  document.querySelectorAll('[data-monster-box]').forEach(function (box) {
    var facts = box.querySelectorAll('[data-fact]');
    if (facts.length) showFact(facts, Math.floor(Math.random() * facts.length));
  });

  // 掛在 document 上：打卡後橫幅整塊換掉，新的那隻也要能戳
  document.addEventListener('click', function (e) {
    var monster = e.target.closest('button.mon[data-lines]');
    if (!monster) return;
    var facts = Array.from(monster.closest('[data-monster-box]').querySelectorAll('[data-fact]'));
    if (facts.length) {
      showFact(facts, (facts.findIndex(function (fact) { return !fact.hidden; }) + 1) % facts.length);
      return;
    }
    var say = sayBox(monster);
    if (!say) return;
    var lines = linesOf(monster);
    say.textContent = lines[(lines.indexOf(say.textContent) + 1) % lines.length];
  });

  var hasMouse = matchMedia('(hover: hover) and (pointer: fine)');
  var reduced = matchMedia('(prefers-reduced-motion: reduce)');

  function pupils() { return document.querySelectorAll('.mon:not(.mon-small, [data-still] *) [data-pupil]'); }

  document.addEventListener('pointermove', function (e) {
    if (!hasMouse.matches || reduced.matches) return;
    pupils().forEach(function (pupil) {
      var eye = pupil.parentNode.querySelector('[data-eye]').getBoundingClientRect();
      var dx = e.clientX - (eye.left + eye.width / 2);
      var dy = e.clientY - (eye.top + eye.height / 2);
      var distance = Math.hypot(dx, dy) || 1;
      var move = Math.min(MAX_MOVE, distance / 6);
      pupil.style.transform = 'translate(' + dx / distance * move + 'px, ' + dy / distance * move + 'px)';
    });
  });

  // 滑鼠離開畫面，回到 CSS 設定的方向
  document.documentElement.addEventListener('pointerleave', function () {
    pupils().forEach(function (pupil) { pupil.style.transform = ''; });
  });
})();
