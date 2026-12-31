// 註冊、登入：欄位都填好才讓擺爛獸把按鈕當餅乾吃掉；被後端退回時，重新載入後把餅乾吐回來。
// 表單照原本的方式馬上送出，動畫在等回應的時候播，不會拖慢。
// 按 Google：先聞一聞、咬一口（約 1 秒）才送出，因為一離開頁面就看不到了。
(function () {
  var form = document.querySelector('form[data-cookie]'), EATEN = 'tl-cookie';
  var wasEaten = false;
  try { wasEaten = sessionStorage.getItem(EATEN) === '1'; sessionStorage.removeItem(EATEN); } catch (e) { }
  if (!form || matchMedia('(prefers-reduced-motion: reduce)').matches) return;

  var button = form.querySelector('.cookie .btn'), eater = form.querySelector('[data-eater]');
  var upper = eater.querySelector('[data-up]'), lower = eater.querySelector('[data-lo]');
  var say = form.querySelector('[data-cookie-say]'), crumbs = form.querySelector('[data-crumbs]');
  var googleForm = document.getElementById('googleForm'), sniff = form.querySelector('[data-sniff]');
  // 聞完才真的送出；播動畫時再按不會重播
  var isSniffing = false, isSniffed = false;
  // 上一頁回來時會重設，還沒跑完的動畫看到號碼不同就停
  var run = 0;

  function wait(ms, no) {
    return new Promise(function (done) { setTimeout(function () { if (no === run) done(); }, ms); });
  }
  function jaw(up, low) { upper.style.transform = 'rotate(' + up + 'deg)'; lower.style.transform = 'rotate(' + low + 'deg)'; }
  function open() { jaw(16, -13); }
  function close() { jaw(-13, 11); }
  function go(x, y, turn) { eater.style.transform = 'translate(' + x + 'px, ' + (y || 0) + 'px) rotate(' + (turn || 0) + 'deg)'; }
  // 右邊咬出三個半圓的缺口
  function cut(x) { button.style.clipPath = "path('M0 0 H" + x + " q-15 8 -3 18 q-18 8 -4 17 q-13 8 2 17 H0 Z')"; }
  function place(x, y) {
    eater.style.transition = 'none';
    go(x, y);
    eater.getBoundingClientRect();
    eater.style.transition = '';
  }

  function reset() {
    run++;
    form.classList.remove('is-eating');
    eater.classList.remove('is-oops');
    button.style.clipPath = button.style.visibility = '';
    crumbs.style.opacity = say.style.opacity = sniff.style.opacity = 0;
    isSniffing = isSniffed = false;
    say.textContent = '';
  }

  // 和後端同樣的基本檢查；沒過就不吃，照原本送出、由後端顯示哪裡要改
  function isFilled() {
    return Array.prototype.every.call(form.querySelectorAll('.field input, #Agree'), function (input) {
      if (input.type === 'checkbox') return input.checked;
      if (!input.value.trim() || !input.validity.valid) return false;
      return input.autocomplete !== 'new-password' || input.value.length >= 8;
    });
  }

  async function eat() {
    var no = ++run, width = button.offsetWidth;
    // 三口吃完，每口至少 86px；按鈕比較寬就咬大口一點
    var step = Math.max(86, (width - 144) / 2);
    open();
    place(width + 84);
    go(width - 90);
    await wait(240, no);
    for (var i = 0; i < 3; i++) {
      var x = width - 102 - step * i;
      go(x - 24); await wait(110, no);
      close(); await wait(90, no);
      cut(x);
      crumbs.style.opacity = 1;
      crumbs.style.transform = 'translateX(' + x + 'px)'; await wait(110, no);
      open(); await wait(90, no);
    }
    go(-70); await wait(120, no);
    close();
    button.style.visibility = 'hidden'; await wait(160, no);
    go(width - 110);
    say.className = 'cookie-say';
    say.textContent = say.dataset.cookieSay;
    say.style.opacity = 1;
    // 嚼到換頁為止
    while (true) {
      jaw(-6, 5); await wait(150, no);
      close(); await wait(150, no);
    }
  }

  async function spit() {
    var no = ++run, width = button.offsetWidth;
    form.classList.add('is-eating');
    eater.classList.add('is-oops');
    button.style.visibility = 'hidden';
    close();
    place(width - 110);
    await wait(420, no);
    jaw(18, -15);
    go(width - 88); await wait(80, no);
    button.style.visibility = '';
    button.animate([
      { transform: 'translateX(' + (width - 86) + 'px) rotate(10deg) scale(.35)' },
      { transform: 'translateX(-10px) rotate(-3deg) scale(1.02)', offset: .75 },
      { transform: 'none' }
    ], { duration: 320, easing: 'ease-out' });
    await wait(340, no);
    say.className = 'cookie-say no';
    say.textContent = '這個不能吃。';
    say.style.opacity = 1;
    close();
    go(width - 16); await wait(1600, no);
    say.style.opacity = 0;
    go(width + 84); await wait(200, no);
    reset();
  }

  async function sniffAndGo() {
    reset();
    isSniffing = true;
    var no = run, width = button.offsetWidth;
    // Google 按鈕在餅乾下面多遠，兩頁不一定一樣
    var down = googleForm.querySelector('.btn-google').getBoundingClientRect().top - button.getBoundingClientRect().top;
    form.classList.add('is-eating');
    sniff.style.top = down - 34 + 'px';
    close();
    place(width + 84, down + 18);
    go(width - 80, down + 18); await wait(160, no);
    sniff.style.opacity = 1;
    for (var i = 0; i < 2; i++) {
      go(width - 90, down + 15); await wait(80, no);
      go(width - 78, down + 19); await wait(80, no);
    }
    sniff.style.opacity = 0;
    // 抬頭看到餅乾，咬一口就走
    open();
    go(width - 90, 20, 6); await wait(150, no);
    go(width - 116); await wait(100, no);
    close(); await wait(80, no);
    cut(width - 92);
    crumbs.style.opacity = 1;
    crumbs.style.transform = 'translateX(' + (width - 122) + 'px)'; await wait(100, no);
    say.className = 'cookie-say no';
    say.textContent = '前往 Google…';
    say.style.opacity = 1;
    go(width - 16);
    isSniffed = true;
    googleForm.requestSubmit();
  }

  googleForm.addEventListener('submit', function (e) {
    if (isSniffed || document.body.classList.contains('is-busy')) return;
    e.preventDefault();
    // 不擋的話，submit-once.js 會以為已經送出，把整頁鎖住
    e.stopImmediatePropagation();
    if (!isSniffing) sniffAndGo();
  });

  form.addEventListener('submit', function () {
    if (document.body.classList.contains('is-busy') || !isFilled()) return;
    reset();
    // submit-once.js 看到這個 class，就不會把字換成「處理中…」
    form.classList.add('is-eating');
    try { sessionStorage.setItem(EATEN, '1'); } catch (e) { }
    eat();
  });

  window.addEventListener('pageshow', function (e) { if (e.persisted) reset(); });

  if (wasEaten && form.dataset.cookie === 'failed') spit();
})();
