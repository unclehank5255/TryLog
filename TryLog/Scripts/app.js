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

  // ---- 帳號選單：在側邊欄裡面，位置固定，只切換開和關 ----
  var userButton = side.querySelector('[data-user-menu]'), userMenu = document.getElementById('userMenu');
  function showUserMenu(isOpen) {
    userMenu.classList.toggle('open', isOpen);
    userButton.setAttribute('aria-expanded', String(isOpen));
  }

  // ---- 選單：按鈕加 data-menu="選單 id" ----
  function closeMenus() {
    showUserMenu(false);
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
    if (e.target.closest('[data-user-menu]')) {
      var isOpen = userMenu.classList.contains('open');
      closeMenus();
      showUserMenu(!isOpen);
      return;
    }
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
    // 帳號選單裡的兩個按鈕會打開設定視窗，選單要一起收掉
    if (!e.target.closest('.menu, .umenu') || e.target.closest('[data-open-settings]')) closeMenus();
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

  // ---- 手機：手指左右滑換到底部的上一格、下一格，放開後才換 ----
  var phone = matchMedia('(max-width: 680px) and (pointer: coarse)'), swipe = null;
  // 可以左右捲的表格要留給它自己捲；視窗、選單、輸入框裡的滑動也不算換頁
  function canSwipe(node) {
    if (node.closest('dialog, .menu, .tabbar, input, select, textarea')) return false;
    for (; node && node !== document.body; node = node.parentElement) {
      if (node.scrollWidth > node.clientWidth + 1 && /auto|scroll/.test(getComputedStyle(node).overflowX)) return false;
    }
    return true;
  }
  document.addEventListener('touchstart', function (e) {
    var t = e.touches[0];
    // 從左右邊 24px 內開始的，是 iPhone「上一頁」的手勢
    var isEdge = t.clientX < 24 || t.clientX > innerWidth - 24;
    swipe = phone.matches && e.touches.length === 1 && !isEdge && canSwipe(e.target) ? { x: t.clientX, y: t.clientY } : null;
  }, { passive: true });
  document.addEventListener('touchcancel', function () { swipe = null; }, { passive: true });
  document.addEventListener('touchend', function (e) {
    if (!swipe) return;
    var t = e.changedTouches[0], dx = t.clientX - swipe.x, dy = t.clientY - swipe.y;
    swipe = null;
    if (Math.abs(dx) < 50 || Math.abs(dx) < Math.abs(dy) * 1.5) return;
    var now = document.querySelector('.tabbar .on'), next = now && (dx < 0 ? now.nextElementSibling : now.previousElementSibling);
    if (next) location.href = next.href;
  }, { passive: true });
})();
