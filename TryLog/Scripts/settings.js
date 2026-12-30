// 電腦的設定視窗和手機的設定頁：打開、切換段落，顯示名稱、頭貼顏色、主題、時區改了就存，修改密碼和刪除帳號要按按鈕。
(function () {
  // 設定頁上沒有視窗，兩邊的內容是同一份 _SettingsBody
  var page = document.getElementById('settingsPage');
  var dialog = page ? null : document.getElementById('settingsDialog');
  var root = page || dialog;
  var body = document.getElementById('settingsBody');
  var nameInput = document.getElementById('settingsName');
  var zone = document.getElementById('settingsZone');
  var token = root.querySelector('input[name="__RequestVerificationToken"]').value;
  var mobile = matchMedia('(max-width: 680px) and (pointer: coarse)');
  var sections = Array.prototype.slice.call(body.querySelectorAll('[data-section]'));
  var jumping = 0;

  // ---- 打開和切換 ----
  function mark(name) {
    root.querySelectorAll('.set-sub').forEach(function (b) { b.classList.toggle('on', b.dataset.go === name); });
    if (!page) return;
    var tab = page.querySelector('.set-tabs .on'), line = document.getElementById('settingsLine');
    line.style.left = tab.offsetLeft + 'px';
    line.style.width = tab.offsetWidth + 'px';
  }

  function go(name, smooth) {
    var target = sections.filter(function (s) { return s.dataset.section === name; })[0] || sections[0];
    mark(target.dataset.section);
    if (page) {
      // 跳過去的途中會經過別段，先不要跟著亮
      clearTimeout(jumping);
      jumping = setTimeout(function () { jumping = 0; }, smooth ? 700 : 60);
      var behavior = smooth && !matchMedia('(prefers-reduced-motion: reduce)').matches ? 'smooth' : 'auto';
      if (target === sections[0]) scrollTo({ top: 0, behavior: behavior });
      else target.scrollIntoView({ block: 'start', behavior: behavior });
      return;
    }
    sections.forEach(function (s) { s.classList.toggle('on', s.dataset.page === target.dataset.page); });
    dialog.querySelectorAll('.set-it[data-page]').forEach(function (b) { b.classList.toggle('on', b.dataset.page === target.dataset.page); });
    document.getElementById('settingsTitle').textContent = dialog.querySelector('.set-it.on').textContent;
    body.scrollTo(0, target.offsetTop < 40 ? 0 : target.offsetTop - 4);
  }

  document.addEventListener('click', function (e) {
    var opener = e.target.closest('[data-open-settings]');
    if (!opener) return;
    var name = opener.dataset.openSettings;
    if (page) { go(name, true); return; }
    if (mobile.matches) { location.href = body.dataset.pageUrl + '#' + name; return; }
    // 視窗關掉時焦點會回到打開前的元素，選單裡的按鈕那時已經藏起來了
    if (opener.closest('.umenu')) document.querySelector('[data-user-menu]').focus();
    addDetectedZone();
    dialog.showModal();
    dialog.dispatchEvent(new Event('settingsopen'));
    document.documentElement.classList.add('set-lock');
    go(name);
  });
  root.addEventListener('click', function (e) {
    if (e.target === dialog) { dialog.close(); return; }
    var link = e.target.closest('[data-go]');
    if (link) go(link.dataset.go, true);
  });

  if (page) {
    addDetectedZone();
    // 往下捲到哪一段，黑線就跟到哪；捲到底一定是最後一段
    addEventListener('scroll', function () {
      if (jumping) return;
      var current = sections[0];
      sections.forEach(function (s) { if (s.getBoundingClientRect().top <= 110) current = s; });
      if (scrollY + innerHeight >= document.documentElement.scrollHeight - 2) current = sections[sections.length - 1];
      mark(current.dataset.section);
    }, { passive: true });
    addEventListener('resize', function () { mark(page.querySelector('.set-tabs .on').dataset.go); });
    go(location.hash.slice(1));
  } else {
    dialog.addEventListener('close', function () { document.documentElement.classList.remove('set-lock'); });
  }

  // ---- 存檔：一次送一個，照順序存，晚改的才不會被早改的蓋掉 ----
  var queue = Promise.resolve();
  function save(url, data, failText) {
    var form = new URLSearchParams(data);
    form.append('__RequestVerificationToken', token);
    var run = function () {
      return fetch(url, { method: 'POST', body: form, credentials: 'same-origin', keepalive: true }).then(function (res) {
        if (res.redirected) throw new Error('登入過期了，請重新登入');
        if (res.status === 204) return null;
        if (res.ok) return res.json();
        return res.text().then(function (text) {
          var plain = (res.headers.get('Content-Type') || '').indexOf('text/plain') === 0;
          throw new Error(plain && text ? text : failText || '沒有存到，請再試一次');
        });
      }, function () { throw new Error('連不上網路，請再試一次'); });
    };
    var result = queue.then(run);
    queue = result.catch(function () { });
    return result;
  }

  function show(id, saved, text, isError, savedText) {
    var box = document.getElementById(id);
    box.textContent = '';
    box.classList.toggle('err', !!isError);
    if (saved) {
      var ok = document.createElement('span');
      ok.className = 'ok';
      ok.textContent = savedText || '✓ 已儲存';
      box.appendChild(ok);
    }
    box.appendChild(document.createTextNode(text || ''));
  }

  // ---- 顯示名稱：離開輸入框或按 Enter 才存 ----
  var savedName = nameInput.value, nameTimer = 0, nameNo = 0;
  nameInput.addEventListener('keydown', function (e) {
    // 注音、拼音選字時按的 Enter 不是要送出
    if (e.key === 'Enter' && !e.isComposing) { e.preventDefault(); nameInput.blur(); }
  });
  nameInput.addEventListener('blur', function () {
    var name = nameInput.value.trim();
    clearTimeout(nameTimer);
    if (!name) {
      nameInput.value = savedName;
      show('settingsNameMsg', false, '請輸入顯示名稱', true);
      return;
    }
    nameInput.value = name;
    if (name === savedName) { show('settingsNameMsg'); return; }
    var no = ++nameNo;
    save(body.dataset.nameUrl, { UserName: name }).then(function (data) {
      savedName = data.userName;
      document.querySelectorAll('[data-user-name]').forEach(function (e) { e.textContent = data.userName; });
      document.querySelectorAll('[data-user-initial]').forEach(function (e) { e.textContent = data.initial; });
      if (no !== nameNo) return;
      show('settingsNameMsg', true);
      nameTimer = setTimeout(function () { show('settingsNameMsg'); }, 1600);
    }).catch(function (err) {
      if (no !== nameNo) return;
      nameInput.value = savedName;
      show('settingsNameMsg', false, err.message, true);
    });
  });

  // ---- 頭貼顏色：先換給使用者看，沒存到再換回來 ----
  var colors = document.getElementById('settingsColors'), colorToggle = document.getElementById('settingsColorToggle');
  var savedColor = colors.querySelector('[aria-pressed="true"]').dataset.color, colorNo = 0;
  function applyColor(color) {
    // 選顏色的按鈕也有名字的第一個字，但顏色是固定的
    document.querySelectorAll('[data-user-initial]:not([data-color])').forEach(function (e) {
      e.className = e.className.replace(/\bav-\d+/, 'av-' + color);
    });
    colors.querySelectorAll('[data-color]').forEach(function (b) { b.setAttribute('aria-pressed', String(b.dataset.color === color)); });
  }
  colorToggle.addEventListener('click', function () {
    colors.hidden = !colors.hidden;
    colorToggle.setAttribute('aria-expanded', String(!colors.hidden));
    colorToggle.textContent = colors.hidden ? '更換' : '完成';
  });
  colors.addEventListener('click', function (e) {
    var button = e.target.closest('[data-color]');
    if (!button) return;
    var color = button.dataset.color, no = ++colorNo;
    applyColor(color);
    show('settingsColorMsg');
    save(body.dataset.colorUrl, { color: color }).then(function () {
      savedColor = color;
    }).catch(function (err) {
      if (no !== colorNo) return;
      applyColor(savedColor);
      show('settingsColorMsg', false, err.message, true);
    });
  });

  // ---- 主題：先換給使用者看，沒存到再換回來 ----
  var themeNo = 0;
  var savedTheme = root.querySelector('input[name="settingsTheme"]:checked').value;
  function applyTheme(value) {
    document.documentElement.dataset.theme = value.toLowerCase();
    root.querySelector('input[name="settingsTheme"][value="' + value + '"]').checked = true;
  }
  root.querySelectorAll('input[name="settingsTheme"]').forEach(function (radio) {
    radio.addEventListener('change', function () {
      var value = radio.value, no = ++themeNo;
      applyTheme(value);
      save(body.dataset.themeUrl, { theme: value }).then(function () {
        savedTheme = value;
        if (no === themeNo) show('settingsThemeMsg', true);
      }).catch(function (err) {
        if (no !== themeNo) return;
        applyTheme(savedTheme);
        show('settingsThemeMsg', false, err.message, true);
      });
    });
  });

  // ---- 修改密碼：規則都由後端檢查，才能做到目前的密碼不對時不提新密碼 ----
  var passwordForm = document.getElementById('settingsPassword'), passwordTimer = 0;
  // 只用 Google 登入的帳號沒有這個表單
  if (passwordForm) {
    var passwordToggle = document.getElementById('settingsPasswordToggle');
    var passwordSubmit = passwordForm.querySelector('[type="submit"]');
    var openPassword = function (isOpen) {
      clearTimeout(passwordTimer);
      passwordForm.reset();
      passwordForm.hidden = !isOpen;
      passwordToggle.setAttribute('aria-expanded', String(isOpen));
      show('settingsPasswordMsg');
      if (isOpen) passwordForm.elements.CurrentPassword.focus();
    };
    passwordToggle.addEventListener('click', function () { openPassword(passwordForm.hidden); });
    document.getElementById('settingsPasswordCancel').addEventListener('click', function () { openPassword(false); });
    root.addEventListener('close', function () { openPassword(false); });

    passwordForm.addEventListener('submit', function (e) {
      e.preventDefault();
      if (passwordSubmit.disabled) return;
      var fields = passwordForm.elements;
      var data = { CurrentPassword: fields.CurrentPassword.value, NewPassword: fields.NewPassword.value, ConfirmPassword: fields.ConfirmPassword.value };
      passwordSubmit.disabled = true;
      show('settingsPasswordMsg');
      // 帶上這台的通知訂閱，後端只留這台，其他裝置的一起停
      window.tryLogPush.getEndpoint().then(function (endpoint) {
        data.endpoint = endpoint;
        return save(passwordForm.action, data);
      }).then(function () {
        show('settingsPasswordMsg', true, '', false, '✓ 已更新');
        passwordTimer = setTimeout(function () { openPassword(false); }, 1200);
      }, function (err) {
        show('settingsPasswordMsg', false, err.message, true);
      }).then(function () {
        passwordForm.reset();
        passwordSubmit.disabled = false;
      });
    });
  }

  // ---- 刪除帳號：填了確認內容才能按，刪完到登入頁 ----
  var deleteForm = document.getElementById('settingsDelete');
  var deleteToggle = document.getElementById('settingsDeleteToggle');
  var deleteInput = document.getElementById('settingsDeleteInput');
  var deleteSubmit = deleteForm.querySelector('[type="submit"]'), isDeleting = false;
  function updateDelete() { deleteSubmit.disabled = isDeleting || !deleteInput.value.trim(); }
  function openDelete(isOpen) {
    deleteForm.reset();
    updateDelete();
    deleteForm.hidden = !isOpen;
    deleteToggle.setAttribute('aria-expanded', String(isOpen));
    show('settingsDeleteMsg');
    if (!isOpen) return;
    deleteInput.focus({ preventScroll: true });
    // 這一段在最下面，不捲的話展開後看不到按鈕
    deleteForm.closest('.set-danger').scrollIntoView({ block: 'nearest' });
  }
  deleteToggle.addEventListener('click', function () { openDelete(deleteForm.hidden); });
  document.getElementById('settingsDeleteCancel').addEventListener('click', function () { openDelete(false); });
  root.addEventListener('close', function () { openDelete(false); });
  deleteInput.addEventListener('input', updateDelete);

  deleteForm.addEventListener('submit', function (e) {
    e.preventDefault();
    if (deleteSubmit.disabled) return;
    isDeleting = true;
    updateDelete();
    show('settingsDeleteMsg');
    save(deleteForm.action, { Confirmation: deleteInput.value }, '沒有刪除，請再試一次').then(function () {
      // 用 replace，按上一頁才不會回到已經刪掉的帳號
      location.replace(deleteForm.dataset.doneUrl);
    }, function (err) {
      isDeleting = false;
      deleteForm.reset();
      updateDelete();
      show('settingsDeleteMsg', false, err.message, true);
    });
  });

  // ---- 時區 ----
  // 瀏覽器所在的時區不在選單裡就補上；存的時候由後端換成資料庫用的名稱
  function addDetectedZone() {
    var name = '';
    try { name = Intl.DateTimeFormat().resolvedOptions().timeZone || ''; } catch (e) { }
    var known = !name || Array.prototype.some.call(zone.options, function (o) {
      return o.value === name || (o.dataset.iana || '').split(' ').indexOf(name) >= 0;
    });
    if (known) return;
    var minutes = -new Date().getTimezoneOffset(), rest = Math.abs(minutes) % 60;
    var gmt = 'GMT' + (minutes < 0 ? '-' : '+') + Math.floor(Math.abs(minutes) / 60) + (rest ? ':' + String(rest).padStart(2, '0') : '');
    zone.add(new Option(name + '（' + gmt + '）', name));
  }

  var savedZone = zone.value, zoneNo = 0;
  zone.addEventListener('change', function () {
    var picked = zone.options[zone.selectedIndex], no = ++zoneNo;
    save(body.dataset.zoneUrl, { timeZone: picked.value }).then(function (data) {
      picked.value = data.id;
      picked.textContent = data.name;
      savedZone = data.id;
      if (no !== zoneNo) return;
      show('settingsZoneMsg', true, data.effectiveDate
        ? '，明天（' + data.effectiveDate + '）起改用「' + data.name + '」算「今天」。今天的打卡照舊。'
        : '，維持用「' + data.name + '」算「今天」。');
    }).catch(function (err) {
      if (no !== zoneNo) return;
      zone.value = savedZone;
      show('settingsZoneMsg', false, err.message, true);
    });
  });
})();
