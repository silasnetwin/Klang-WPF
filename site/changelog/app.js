// Language switching, the settings popover and the highlighter for the changelog.
// German is the source text in index.html; translations live in i18n.js.
(() => {
  const dictionaries = window.KLANG_I18N || {};
  const locales = { de: 'de-DE', en: 'en-US', fr: 'fr-FR' };
  const storageLanguage = 'klang-changelog-lang';
  const storageMarker = 'klang-changelog-marker';
  const originals = new Map();
  const originalTitle = document.title;
  const description = document.querySelector('meta[name="description"]');
  const originalDescription = description ? description.getAttribute('content') : '';

  const read = key => { try { return localStorage.getItem(key); } catch { return null; } };
  const write = (key, value) => { try { localStorage.setItem(key, value); } catch { } };

  let language = read(storageLanguage);
  if (!locales[language]) language = 'de';

  const translation = (key, lang) => {
    if (lang === 'de') return null;
    const dictionary = dictionaries[lang];
    return dictionary && Object.prototype.hasOwnProperty.call(dictionary, key) ? dictionary[key] : null;
  };

  const localize = lang => {
    document.documentElement.lang = lang;
    document.querySelectorAll('[data-i18n]').forEach(element => {
      const key = element.dataset.i18n;
      if (!originals.has(element)) originals.set(element, element.innerHTML);
      const text = translation(key, lang);
      element.innerHTML = text === null ? originals.get(element) : text;
    });
    document.querySelectorAll('[data-i18n-aria]').forEach(element => {
      if (!originals.has(element)) originals.set(element, element.getAttribute('aria-label') || '');
      const text = translation(element.dataset.i18nAria, lang);
      element.setAttribute('aria-label', text === null ? originals.get(element) : text);
    });
    // Dates come from the datetime attribute, so every language gets its own format.
    document.querySelectorAll('time[datetime]').forEach(time => {
      const date = new Date(time.getAttribute('datetime') + 'T12:00:00');
      if (Number.isNaN(date.getTime())) return;
      time.textContent = new Intl.DateTimeFormat(locales[lang], { day: 'numeric', month: 'long', year: 'numeric' }).format(date);
    });
    const title = translation('page.title', lang);
    document.title = title === null ? originalTitle : title;
    if (description) {
      const text = translation('page.description', lang);
      description.setAttribute('content', text === null ? originalDescription : text);
    }
    document.querySelectorAll('.lang button').forEach(button => {
      const active = button.dataset.lang === lang;
      button.classList.toggle('active', active);
      button.setAttribute('aria-pressed', String(active));
    });
    language = lang;
    write(storageLanguage, lang);
  };

  // Wrap every entry so the marker stroke hugs the words. Runs again after each
  // language change because a translation replaces the entry content.
  const wrapMarkers = () => {
    document.querySelectorAll('.release-body li').forEach(entry => {
      if (entry.querySelector(':scope > .mark')) return;
      const mark = document.createElement('span');
      mark.className = 'mark';
      while (entry.firstChild) mark.appendChild(entry.firstChild);
      entry.appendChild(mark);
      entry.classList.add('marked');
    });
  };

  const markerToggle = document.getElementById('marker-toggle');
  const setMarker = on => {
    document.body.classList.toggle('marker', on);
    markerToggle.checked = on;
    write(storageMarker, on ? 'on' : 'off');
  };



  const refresh = () => { localize(language); wrapMarkers(); };

  document.querySelectorAll('.lang button').forEach(button =>
    button.addEventListener('click', () => { language = button.dataset.lang; refresh(); }));

  markerToggle.addEventListener('change', () => setMarker(markerToggle.checked));

  const gear = document.getElementById('gear');
  const panel = document.getElementById('settings-panel');
  const setPanel = open => {
    panel.hidden = !open;
    gear.setAttribute('aria-expanded', String(open));
  };
  gear.addEventListener('click', event => { event.stopPropagation(); setPanel(panel.hidden); });
  document.addEventListener('click', event => {
    if (!panel.hidden && !panel.contains(event.target)) setPanel(false);
  });
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && !panel.hidden) { setPanel(false); gear.focus(); }
  });

  const setupReveal = () => {
    document.documentElement.classList.add('js-reveal');
    const items = document.querySelectorAll('.release');
    if (!('IntersectionObserver' in window)) { items.forEach(i => i.classList.add('visible')); return; }
    const io = new IntersectionObserver((entries) => {
      entries.forEach(e => { if (e.isIntersecting) { e.target.classList.add('visible'); io.unobserve(e.target); } });
    }, { threshold: 0.08, rootMargin: '0px 0px -40px 0px' });
    items.forEach(i => io.observe(i));
  };

  setMarker(read(storageMarker) !== 'off');
  refresh();
  setupReveal();
})();

