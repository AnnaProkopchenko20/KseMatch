(() => {
  'use strict';
  const contactForm = document.querySelector('[data-contact-track]');
  if (contactForm) {
    let tracked = false;
    document.querySelectorAll('[data-contact-link]').forEach(link => {
      const record = event => {
        if ((event.type === 'auxclick' && event.button !== 1) || tracked) return;
        tracked = true;
        // Keep the actual link click synchronous so the browser can launch Slack.
        // Record the intent separately, without delaying app or web navigation.
        fetch(contactForm.action, { method: 'POST', body: new FormData(contactForm), credentials: 'same-origin', keepalive: true })
          .then(response => { if (!response.ok) tracked = false; })
          .catch(() => { tracked = false; });
      };
      link.addEventListener('click', record);
      link.addEventListener('auxclick', record);
    });
  }
  const file = document.querySelector('[data-poster-input]');
  const preview = document.querySelector('[data-poster-preview]');
  if (file && preview) {
    const zone = document.querySelector('[data-poster-zone]');
    const status = document.querySelector('[data-poster-status]');
    const clear = document.querySelector('[data-poster-clear]');
    const remove = document.querySelector('#RemovePoster');
    const original = preview.getAttribute('src');
    let blob;
    const error = chosen => !chosen.size ? 'Choose a non-empty image.'
      : chosen.size > 5 * 1024 * 1024 ? 'Choose an image up to 5 MB.'
      : !['image/jpeg', 'image/png', 'image/webp'].includes(chosen.type) && !/\.(jpe?g|png|webp)$/i.test(chosen.name)
        ? 'Choose a JPEG, PNG or WebP image.' : '';
    const render = () => {
      if (blob) URL.revokeObjectURL(blob);
      blob = undefined;
      const chosen = file.files[0];
      const message = chosen ? error(chosen) : '';
      file.setCustomValidity(message);
      if (status) status.textContent = message || (chosen ? `Selected: ${chosen.name}` : remove?.checked ? 'Poster will be removed when you save.' : '');
      if (chosen && !message) {
        blob = URL.createObjectURL(chosen);
        preview.src = blob;
        preview.hidden = false;
      } else {
        if (original && !remove?.checked) preview.src = original;
        else preview.removeAttribute('src');
        preview.hidden = !original || !!remove?.checked;
      }
      if (clear) clear.hidden = !chosen && preview.hidden;
    };
    const select = files => {
      if (files.length !== 1 || error(files[0])) {
        if (status) status.textContent = files.length !== 1 ? 'Choose one image at a time.' : error(files[0]);
        return;
      }
      try {
        const transfer = new DataTransfer();
        transfer.items.add(files[0]);
        file.files = transfer.files;
        file.dispatchEvent(new Event('change', { bubbles: true }));
      } catch {
        if (status) status.textContent = 'This browser cannot attach that image directly. Use Choose file instead.';
      }
    };
    file.addEventListener('change', () => {
      if (file.files.length && remove) remove.checked = false;
      render();
    });
    remove?.addEventListener('change', () => { if (remove.checked) file.value = ''; render(); });
    clear?.addEventListener('click', () => { file.value = ''; if (remove) remove.checked = true; render(); });
    zone?.addEventListener('dragover', event => { event.preventDefault(); zone.classList.add('drag-active'); });
    zone?.addEventListener('dragleave', event => { if (!zone.contains(event.relatedTarget)) zone.classList.remove('drag-active'); });
    zone?.addEventListener('drop', event => {
      event.preventDefault(); zone.classList.remove('drag-active');
      const files = Array.from(event.dataTransfer?.files || []);
      if (files.length) select(files);
      else if (status) status.textContent = 'Drop an image file here. Image links are not uploaded.';
    });
    file.closest('form')?.addEventListener('paste', event => {
      const files = Array.from(event.clipboardData?.files || []);
      if (!files.length) return; // Ordinary text paste is left intact.
      event.preventDefault(); select(files);
    });
    render();
  }
  const contacted = document.querySelector('#Contacted');
  const followup = document.querySelector('.contact-followup');
  if (contacted && followup) {
    const sync = () => { followup.disabled = contacted.value !== 'true'; };
    contacted.addEventListener('change', sync); sync();
  }
  const decide = document.querySelector('#DecideTime');
  const times = document.querySelector('.post-times');
  if (decide && times) {
    const sync = () => { times.disabled = decide.checked; };
    decide.addEventListener('change', sync);
    sync();
  }
  const nudge = document.querySelector('#feedback-nudge');
  if (nudge && nudge.showModal) {
    const later = nudge.querySelector('[data-feedback-later]');
    nudge.addEventListener('cancel', event => { event.preventDefault(); later.requestSubmit(); });
    const key = `ksematch.feedbackNudge.v1.${nudge.dataset.actor}`;
    let shown = false;
    try { shown = sessionStorage.getItem(key) === 'shown'; } catch { /* The reminder also works with storage blocked. */ }
    if (nudge.dataset.autoStart === 'true' && !shown) {
      nudge.showModal();
      nudge.querySelector('a').focus();
      // At most one automatic nudge per account/tab session, even with many due events.
      try { sessionStorage.setItem(key, 'shown'); } catch { /* Keep the visible banner as fallback. */ }
    }
  }
  const dialog = document.querySelector('#app-tour');
  const form = document.querySelector('[data-tour-seen]');
  if (!dialog || !form || !dialog.showModal) return;
  const steps = [
    ['Find a plan', 'Browse events and plans shared by the KSE community. Open any card for the full details and poster.', '#event-list'],
    ['Find company', 'On a plan, choose I’m interested to appear on its list. Contact the creator or another interested person through their Slack profile. Interest does not book a place or ticket.', '#event-list'],
    ['Make yourself reachable', 'Open your profile from the avatar, connect Slack, and publish your display name before joining or posting. Your Google email stays private.', '#my-profile-link'],
    ['Share your own event', 'Post a club event, concert or hangout, with an optional poster. Everyone here can express interest. Manage your plans from My posts.', '#post-plan-link'],
    ['Leave feedback after the event', 'After an event ends, tell us whether you went and found company. Give feedback from the reminder above the events list, the event page, or Past events & feedback. Not going or not finding company is useful feedback too.', document.querySelector('#feedback-reminders') ? '#feedback-reminders' : '#past-events-link']
  ];
  let index = 0;
  let opener;
  let saving = false;
  const back = dialog.querySelector('[data-tour-back]');
  const next = dialog.querySelector('[data-tour-next]');
  const skip = dialog.querySelector('[data-tour-skip]');
  const status = dialog.querySelector('[data-tour-status]');
  const closeForNow = dialog.querySelector('[data-tour-close]');
  const clear = () => document.querySelectorAll('.tour-target').forEach(x => x.classList.remove('tour-target'));
  const render = () => {
    clear();
    const [title, description, selector] = steps[index];
    dialog.querySelector('#tour-title').textContent = title;
    dialog.querySelector('#tour-description').textContent = description;
    const feedbackPreview = dialog.querySelector('[data-tour-feedback-preview]');
    if (feedbackPreview) feedbackPreview.hidden = index !== steps.length - 1;
    dialog.querySelector('[data-tour-progress]').textContent = `STEP ${index + 1} OF ${steps.length}`;
    back.disabled = index === 0;
    next.textContent = index === steps.length - 1 ? 'Finish' : 'Next';
    const target = document.querySelector(selector);
    target?.classList.add('tour-target');
    target?.scrollIntoView({ block: 'center', behavior: 'instant' });
    status.textContent = '';
    closeForNow.hidden = true;
  };
  const close = async () => {
    if (saving) return;
    saving = true;
    next.disabled = skip.disabled = back.disabled = true;
    status.textContent = 'Saving your preference…';
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 10000);
    try {
      const response = await fetch(form.action, { method: 'POST', body: new FormData(form), credentials: 'same-origin', headers: { Accept: 'application/json' }, signal: controller.signal });
      if (!response.ok || !response.headers.get('content-type')?.includes('application/json')) throw new Error();
      dialog.close();
      clear();
      document.querySelector('.tour-welcome')?.remove();
      if (opener?.isConnected) opener.focus();
    } catch {
      status.textContent = 'Could not save your preference. Try again, or close for now; the welcome prompt may appear next time.';
      closeForNow.hidden = false;
    } finally {
      clearTimeout(timeout);
      saving = false;
      next.disabled = skip.disabled = false;
      back.disabled = index === 0;
    }
  };
  const open = button => { opener = button; index = 0; render(); dialog.showModal(); next.focus(); };
  document.querySelectorAll('[data-tour-start]').forEach(button => {
    button.hidden = false;
    button.addEventListener('click', () => open(button));
  });
  back.addEventListener('click', () => { if (index > 0) { index--; render(); } });
  next.addEventListener('click', () => { if (index < steps.length - 1) { index++; render(); } else close(); });
  skip.addEventListener('click', close);
  closeForNow.addEventListener('click', () => { dialog.close(); clear(); if (opener?.isConnected) opener.focus(); });
  dialog.addEventListener('cancel', event => { event.preventDefault(); close(); });
  if (dialog.dataset.autoStart === 'true') open(document.querySelector('#post-plan-link'));
})();
