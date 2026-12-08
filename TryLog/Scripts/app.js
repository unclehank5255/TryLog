// 登入後每一頁共用：側邊欄收合、選單、對話框。
(function () {
  var root = document.documentElement;
  var side = document.getElementById('side');
  var toggle = document.getElementById('sideToggle');
  var narrow = matchMedia('(pointer: fine) and (max-width: 1180px)');
  var floating = false;

  function savedCollapsed() {
    try { return localStorage.getItem('tl-side') === 'col'; } catch (e) { return false; }
  }

  function applySide() {
    if (!narrow.matches) floating = false;
    var mini = narrow.matches ? !floating : savedCollapsed();
    root.classList.toggle('side-mini', mini);
    root.classList.toggle('side-float', floating);
    toggle.title = mini ? '展開側邊欄' : '收合側邊欄';
    toggle.setAttribute('aria-label', toggle.title);
    toggle.setAttribute('aria-expanded', String(!mini));
  }

  toggle.addEventListener('click', function () {
    if (narrow.matches) {
      floating = !floating;
    } else {
      try { localStorage.setItem('tl-side', savedCollapsed() ? 'exp' : 'col'); } catch (e) { }
    }
    applySide();
  });
  narrow.addEventListener('change', applySide);
  applySide();

  // ---- 選單：按鈕加 data-menu="選單 id" ----
  function closeMenus() {
    document.querySelectorAll('.menu:not([hidden])').forEach(function (m) { m.hidden = true; });
    document.querySelectorAll('[data-menu][aria-expanded="true"]').forEach(function (b) { b.setAttribute('aria-expanded', 'false'); });
  }

  function placeMenu(menu, button) {
    var gap = 6, edge = 8, r = button.getBoundingClientRect();
    menu.hidden = false;
    // data-menu-align="end" 的按鈕：選單右邊對齊按鈕右邊，往左打開
    var left = button.dataset.menuAlign === 'end' ? r.right - menu.offsetWidth : r.left;
    left = Math.min(left, innerWidth - menu.offsetWidth - edge);
    var below = r.bottom + gap + menu.offsetHeight <= innerHeight - edge;
    menu.style.left = Math.max(edge, left) + 'px';
    menu.style.top = (below ? r.bottom + gap : r.top - gap - menu.offsetHeight) + 'px';
  }

  document.addEventListener('click', function (e) {
    var button = e.target.closest('[data-menu]');
    if (button) {
      var menu = document.getElementById(button.dataset.menu), wasOpen = !menu.hidden;
      closeMenus();
      if (!wasOpen) {
        placeMenu(menu, button);
        button.setAttribute('aria-expanded', 'true');
      }
      return;
    }
    if (!e.target.closest('.menu')) closeMenus();
    if (floating && !side.contains(e.target)) { floating = false; applySide(); }
  });

  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape') return;
    closeMenus();
    if (floating) { floating = false; applySide(); }
  });
  addEventListener('resize', closeMenus);

  // ---- 對話框裡加 data-close 的按鈕會關掉它 ----
  document.addEventListener('click', function (e) {
    var button = e.target.closest('[data-close]');
    if (button) button.closest('dialog').close();
  });
})();
