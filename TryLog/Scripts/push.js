// 設定的「通知」：開啟和關閉這台裝置、裝置列表、測試通知；登出和換人登入時停掉這台的通知。
(function () {
  var page = document.getElementById('settingsPage'), root = page || document.getElementById('settingsDialog');
  var data = document.getElementById('settingsBody').dataset;
  var token = root.querySelector('input[name="__RequestVerificationToken"]').value;
  var $ = function (id) { return document.getElementById(id); };
  var toggle = $('pushToggle'), test = $('pushTest'), list = $('pushDevices');
  var isSupported = 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
  var agent = navigator.userAgent, isOn = false, isBusy = false;
  // iPad 的 Safari 會說自己是 Mac，用有沒有多點觸控分辨
  var isApple = /iPhone|iPad/.test(agent) || /Macintosh/.test(agent) && navigator.maxTouchPoints > 1;

  // 記下這台是誰開的，換人登入時才認得出來
  var OWNER = 'tl-push-owner', CHECKED = 'tl-push-checked';
  function read(store, key) { try { return window[store].getItem(key); } catch (e) { return null; } }
  function write(store, key, value) {
    try { if (value === null) window[store].removeItem(key); else window[store].setItem(key, value); } catch (e) { }
  }

  function getSubscription() {
    if (!isSupported) return Promise.resolve(null);
    return navigator.serviceWorker.getRegistration(data.pushWorker)
      .then(function (r) { return r ? r.pushManager.getSubscription() : null; })
      .catch(function () { return null; });
  }

  function getEndpoint() { return getSubscription().then(function (s) { return s ? s.endpoint : ''; }); }

  // 給其他頁面用：改密碼時要留下這台；目標視窗要知道這台開了沒（state 在查完之前是空的）
  window.tryLogPush = { getEndpoint: getEndpoint, state: '' };

  // 只停掉瀏覽器這邊；資料庫那筆由呼叫的人處理
  function dropSubscription() {
    write('localStorage', OWNER, null);
    return getSubscription().then(function (s) { return s && s.unsubscribe(); }).catch(function () { });
  }

  function post(url, fields) {
    var form = new URLSearchParams(fields);
    form.append('__RequestVerificationToken', token);
    return fetch(url, { method: 'POST', body: form, credentials: 'same-origin', keepalive: true }).then(function (res) {
      if (res.redirected) throw new Error('登入過期了，請重新登入');
      if (res.ok) return res;
      return res.text().then(function (text) {
        var isPlain = (res.headers.get('Content-Type') || '').indexOf('text/plain') === 0;
        var error = new Error(isPlain && text ? text : '沒有成功，請再試一次');
        error.status = res.status;
        throw error;
      });
    }, function () { throw new Error('連不上網路，請再試一次'); });
  }

  // ---- 畫面 ----
  function say(text, isError) {
    $('pushMsg').textContent = text || '';
    $('pushMsg').classList.toggle('err', !!isError);
  }

  function draw() {
    var isBlocked = isSupported && Notification.permission === 'denied';
    var state = isBlocked ? 'blocked' : isOn ? 'on' : 'off';
    $('pushState').className = 'nt-state ' + state;
    $('pushState').lastElementChild.textContent = { off: '未開啟', on: '已開啟', blocked: '被瀏覽器封鎖' }[state];
    toggle.hidden = !data.pushKey || !isSupported || isBlocked;
    toggle.disabled = isBusy;
    toggle.textContent = isOn ? '關閉' : '開啟';
    toggle.classList.toggle('primary', !isOn);
    $('pushBlocked').hidden = !isBlocked;
    $('pushTestBox').hidden = !isOn || isBlocked;
    $('pushNone').hidden = !!data.pushKey && isSupported;
    $('pushNone').textContent = !data.pushKey ? '這個網站還沒設定通知'
      : isApple ? 'iPhone、iPad 要先把 TryLog 加入主畫面，再從主畫面打開，步驟在下面。' : '這個瀏覽器不支援通知，請換一個瀏覽器。';
    root.querySelectorAll('.nt-dot').forEach(function (dot) { dot.hidden = !data.pushKey || state === 'on'; });
    // 目標視窗要提醒「這台收不到」，狀態變了就通知它
    window.tryLogPush.state = state;
    document.dispatchEvent(new Event('pushstate'));
  }

  // 有沒有開，以資料庫的列表為準：可能已經從別台裝置移除了
  function showDevices(res) {
    return res.text().then(function (html) {
      list.innerHTML = html;
      isOn = !!list.querySelector('[data-current="true"]');
      write('localStorage', OWNER, isOn ? data.userId : null);
      if (!isOn) return dropSubscription();
    });
  }

  function loadDevices() {
    return getEndpoint().then(function (endpoint) { return post(data.pushDevicesUrl, { endpoint: endpoint }); })
      .then(showDevices)
      .catch(function (err) { say(err.message, true); });
  }

  function run(action) {
    if (isBusy) return;
    isBusy = true;
    say('');
    draw();
    action().catch(function (err) { say(err.message, true); }).then(function () { isBusy = false; draw(); });
  }

  // ---- 開啟和關閉 ----
  function keyBytes(text) {
    var raw = atob(text.replace(/-/g, '+').replace(/_/g, '/'));
    return Uint8Array.from(raw, function (c) { return c.charCodeAt(0); });
  }

  function turnOn() {
    return Notification.requestPermission().then(function (permission) {
      if (permission === 'denied') return null;
      if (permission !== 'granted') throw new Error('還沒選「允許」，請再按一次「開啟」');
      return navigator.serviceWorker.register(data.pushWorker)
        .then(function () { return navigator.serviceWorker.ready; })
        .then(function (registration) {
          // 舊訂閱可能綁著換掉之前的金鑰，不先取消會訂閱失敗
          return dropSubscription().then(function () {
            return registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: keyBytes(data.pushKey) });
          });
        })
        .catch(function () { throw new Error('瀏覽器沒有開成功，請再試一次'); })
        .then(function (subscription) {
          var keys = subscription.toJSON().keys;
          return post(data.pushSubscribeUrl, { Endpoint: subscription.endpoint, P256dh: keys.p256dh, Auth: keys.auth });
        })
        .then(showDevices)
        .catch(function (err) {
          // 資料庫沒存到，瀏覽器這邊也要取消，兩邊才一致
          return dropSubscription().then(function () { throw err; });
        });
    });
  }

  function turnOff() {
    return getEndpoint().then(function (endpoint) {
      return dropSubscription().then(function () {
        isOn = false;
        return post(data.pushUnsubscribeUrl, { endpoint: endpoint });
      });
    }).then(showDevices);
  }

  toggle.addEventListener('click', function () { run(isOn ? turnOff : turnOn); });

  test.addEventListener('click', function () {
    test.disabled = true;
    $('pushTestMsg').textContent = '傳送中…';
    getEndpoint().then(function (endpoint) { return post(data.pushTestUrl, { endpoint: endpoint }); }).then(function () {
      $('pushTestMsg').textContent = '✓ 已傳送，幾秒內沒跳出來的話，可能是系統的勿擾模式或通知設定擋住了';
    }).catch(function (err) {
      $('pushTestMsg').textContent = err.message;
      if (err.status !== 410) return null;
      // 已經失效的話測試按鈕會收起來，訊息改寫在上面
      return loadDevices().then(function () { say(err.message, true); draw(); });
    }).then(function () { test.disabled = false; });
  });

  list.addEventListener('click', function (e) {
    var button = e.target.closest('[data-remove]');
    if (!button) return;
    run(function () {
      return getEndpoint().then(function (endpoint) { return post(data.pushRemoveUrl, { id: button.dataset.remove, endpoint: endpoint }); })
        .then(showDevices);
    });
  });

  $('pushHelp').addEventListener('click', function (e) {
    var tab = e.target.closest('[data-device]');
    if (tab) showHelp(tab.dataset.device);
  });
  function showHelp(device) {
    $('pushHelp').querySelectorAll('button[data-device]').forEach(function (b) {
      b.classList.toggle('on', b.dataset.device === device);
      b.setAttribute('aria-pressed', String(b.dataset.device === device));
    });
    $('pushHelp').querySelectorAll('ol').forEach(function (o) { o.hidden = o.dataset.steps !== device; });
  }
  showHelp(isApple ? 'ios' : /Android/.test(agent) ? 'android' : 'pc');

  // settings.js 打開視窗時通知這裡，平常換頁不用查裝置
  root.addEventListener('settingsopen', function () {
    say('');
    $('pushTestMsg').textContent = '按一下確認這台裝置收得到';
    loadDevices().then(draw);
  });

  // ---- 登入後第一頁：這台的訂閱不是現在這個人的，就停掉 ----
  getSubscription().then(function (subscription) {
    var isKnown = read('localStorage', OWNER) === data.userId && read('sessionStorage', CHECKED) === data.userId;
    isOn = !!subscription && isKnown;
    if (!subscription || isKnown) return null;
    return post(data.pushCheckUrl, { endpoint: subscription.endpoint })
      .then(function (res) { return res.json(); })
      .then(function (answer) {
        isOn = answer.isMine;
        write('sessionStorage', CHECKED, data.userId);
        if (!isOn) return dropSubscription();
        write('localStorage', OWNER, data.userId);
      });
  }).catch(function () { }).then(function () {
    draw();
    // 設定頁一打開就看得到裝置列表
    if (page) return loadDevices().then(draw);
  });

  // ---- 登出：先停掉這台的通知再送出 ----
  var isLeaving = false;
  document.querySelectorAll('form[data-logout]').forEach(function (form) {
    form.addEventListener('submit', function (e) {
      e.preventDefault();
      if (isLeaving) return;
      isLeaving = true;
      var stop = getSubscription().then(function (subscription) {
        if (!subscription) return null;
        form.elements.endpoint.value = subscription.endpoint;
        return dropSubscription();
      });
      // 瀏覽器沒回應也不能卡住登出
      var limit = new Promise(function (done) { setTimeout(done, 2000); });
      Promise.race([stop, limit]).catch(function () { }).then(function () { form.submit(); });
    });
  });
  // 按上一頁回來時，頁面還是登出前的樣子，不重設的話登出會按不動
  addEventListener('pageshow', function () { isLeaving = false; });
})();
