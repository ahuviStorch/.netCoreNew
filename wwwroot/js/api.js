/*
 * שכבת API של הצד-לקוח.
 *
 * עקרונות:
 * - אסימון הגישה (access token) חי **רק בזיכרון של הדף** (משתנה מודול).
 *   לא localStorage, לא sessionStorage, לא cookie שמנוהל ב-JS.
 *   הסיבה: XSS יכול לקרוא localStorage; משתנה בזיכרון נעלם עם רענון הדף.
 * - הרענון (refresh) מתבצע דרך cookie HttpOnly ששולח הדפדפן אוטומטית
 *   ל-/auth/refresh. ה-JS לא רואה אותו בכלל.
 * - כל קריאה ל-API עוברת דרך apiFetch که מטפל ב-401 ומנסה refresh פעם אחת.
 * - אין כאן שום לוגיקה של אימות (השוואת סיסמאות, הרשאות וכו') – השרת בלבד מחליט.
 */
(function () {
  'use strict';

  // אסימון הגישה – בזיכרון בלבד. מתאפס בכל רענון דף.
  let accessToken = null;

  // מניעת מרוץ: אם שתי קריאות API מקבלות 401 במקביל, אסור לשלוח שני
  // refresh במקביל (השני יראה את ה-cookie שכבר נצרך). משתמשים ב-Promise משותף.
  let refreshInFlight = null;

  /**
   * קריאה ל-/auth/refresh. מחזיר true אם הצליח וקיבל אסימון חדש.
   * שולח credentials: 'same-origin' כדי שה-cookie HttpOnly ילך איתו.
   * שולח Content-Type: application/json כי ה-endpoint מצפה ל-body.
   * אין צורך ב-CSRF header נפרד: ה-cookie מוגדר SameSite=Strict,
   * כך שהדפדפן לא שולח אותו בבקשות חוצות-אתרים.
   */
  function refreshAccessToken() {
    if (refreshInFlight) return refreshInFlight;

    refreshInFlight = fetch('/auth/refresh', {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' },
      body: '{}'
    })
      .then((res) => {
        if (!res.ok) {
          accessToken = null;
          return false;
        }
        return res.json().then((data) => {
          if (data && data.accessToken) {
            accessToken = data.accessToken;
            return true;
          }
          accessToken = null;
          return false;
        });
      })
      .catch(() => {
        accessToken = null;
        return false;
      })
      .finally(() => {
        refreshInFlight = null;
      });

    return refreshInFlight;
  }

  /**
   * wrapper ל-fetch של API.
   * - מוסיף Authorization: Bearer מהאסימון בזיכרון.
   * - על 401 וניסיון ראשון בלבד: מנסה refresh, ואם הצליח – חוזר על הקריאה.
   * - שולח credentials: 'same-origin' (חשוב ל-cookie של refresh).
   *
   * @param {string} url
   * @param {RequestInit} [options]
   * @param {boolean} [allowRefresh=true] מניעת לולאה אינסופית כשקוראים ל-refresh עצמו.
   */
  async function apiFetch(url, options = {}, allowRefresh = true) {
    const opts = Object.assign({}, options);
    opts.credentials = 'same-origin';
    opts.headers = Object.assign({}, options.headers || {});

    if (accessToken) {
      opts.headers['Authorization'] = 'Bearer ' + accessToken;
    }

    // JSON כברירת מחדל אם יש body שאינו FormData.
    if (opts.body && typeof opts.body === 'string' && !opts.headers['Content-Type']) {
      opts.headers['Content-Type'] = 'application/json';
    }

    let res = await fetch(url, opts);

    if (res.status === 401 && allowRefresh) {
      const ok = await refreshAccessToken();
      if (ok) {
        // ניסיון שני, עם האסימון החדש.
        return apiFetch(url, options, false);
      }
    }

    return res;
  }

  /** קובע אסימון גישה לאחר התחברות מוצלחת. */
  function setAccessToken(token) {
    accessToken = token;
  }

  /** מחזיר את האסימון הנוכחי (בעיקר לבדיקות). */
  function getAccessToken() {
    return accessToken;
  }

  /** מנקה את האסימון בזיכרון. */
  function clearAccessToken() {
    accessToken = null;
  }

  // מפרסם למרחב הגלובלי (אין bundler – קובץ JS אחד שנטען בכל דף).
  window.Api = {
    fetch: apiFetch,
    refresh: refreshAccessToken,
    setAccessToken,
    getAccessToken,
    clearAccessToken
  };
})();
