(() => {
  'use strict';
  const file = document.querySelector('[data-poster-input]');
  const preview = document.querySelector('[data-poster-preview]');
  if (file && preview) {
    const original = preview.getAttribute('src');
    let blob;
    file.addEventListener('change', () => {
      if (blob) URL.revokeObjectURL(blob);
      const chosen = file.files[0];
      file.setCustomValidity(chosen && chosen.size > 5 * 1024 * 1024 ? 'Choose an image up to 5 MB.' : '');
      if (chosen && chosen.size <= 5 * 1024 * 1024) {
        blob = URL.createObjectURL(chosen);
        preview.src = blob;
        preview.hidden = false;
      } else {
        if (original) preview.src = original;
        else preview.removeAttribute('src');
        preview.hidden = !original;
      }
    });
  }
  const decide = document.querySelector('#DecideTime');
  const times = document.querySelector('.post-times');
  if (decide && times) {
    const sync = () => { times.disabled = decide.checked; };
    decide.addEventListener('change', sync);
    sync();
  }
  const dialog = document.querySelector('#app-tour');
  const form = document.querySelector('[data-tour-seen]');
  if (!dialog || !form || !dialog.showModal) return;
  const steps = [
    ['Find a plan', 'Browse events and plans shared by the KSE community. Open any card for the full details and poster.', '#event-list'],
    ['Find company', 'On a plan, choose I’m interested to appear on its list. Contact the creator or another interested person through their Slack profile. Interest does not book a place or ticket.', '#event-list'],
    ['Make yourself reachable', 'Publish your display name and KSE Slack member ID in My profile before joining or posting. Your Google email stays private.', '#my-profile-link'],
    ['Share your own plan', 'Post a club event, concert or hangout, with an optional poster. Everyone here can express interest. Manage your plans from My posts.', '#post-plan-link'],
    ['Tell us how it went', 'After a plan ends, a short check-in asks whether you went, found company and enjoyed it. Find it under Past events & check-ins. You can reopen this tour from Show me around.', '#past-events-link']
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
