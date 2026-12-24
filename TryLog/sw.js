// 推播用的 Service Worker：網頁關掉時由瀏覽器叫醒，負責跳出通知和處理點擊。要放在網站根目錄，才管得到每一頁。
self.addEventListener('install', function () { self.skipWaiting(); });

self.addEventListener('push', function (e) {
  var data = {};
  try { data = e.data.json(); } catch (err) { }
  // 每次收到都要跳出通知，不然瀏覽器會取消這個網站的訂閱
  e.waitUntil(self.registration.showNotification(data.title || 'TryLog', {
    body: data.body || '',
    icon: new URL('Content/icons/icon-192.png', self.registration.scope).href
  }));
});

self.addEventListener('notificationclick', function (e) {
  var goal = new URL('Goal', self.registration.scope).href;
  e.notification.close();
  e.waitUntil(self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then(function (pages) {
    var open = pages.filter(function (p) { return p.url.split(/[?#]/)[0] === goal; })[0];
    return open ? open.focus() : self.clients.openWindow(goal);
  }));
});
