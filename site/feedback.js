(() => {
  const form = document.getElementById('feedback');
  const id = form.dataset.formId;
  // Without a configured endpoint leave the GitHub alternative available.
  if (!/^[a-z0-9]{8,32}$/i.test(id) || !window.fetch || !window.AbortController) return;
  const status = document.getElementById('feedback-status');
  const send = form.querySelector('button');
  const message = form.elements.namedItem('message');
  message.addEventListener('input', () => message.setCustomValidity(''));

  form.addEventListener('submit', async event => {
    event.preventDefault();
    if (send.disabled) return;
    if (!message.value.trim()) {
      message.setCustomValidity('Please enter a message.');
      message.reportValidity();
      return;
    }
    const data = new FormData(form);
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 20000);
    send.disabled = true;
    form.querySelectorAll('input, textarea, select').forEach(field => { field.disabled = true; });
    status.textContent = 'Sending…';
    status.dataset.state = 'pending';
    try {
      const response = await fetch('https://formspree.io/f/' + id, {
        method: 'POST', body: data, headers: { Accept: 'application/json' },
        credentials: 'omit', signal: controller.signal
      });
      if (!response.ok) {
        status.dataset.state = 'error';
        status.textContent = response.status === 429
          ? 'The form has reached its limit. Try later or use GitHub below.'
          : 'Unable to send. Check your entries or use GitHub below.';
        return;
      }
      form.reset();
      status.dataset.state = 'success';
      status.textContent = 'Thank you! Your message was submitted.';
    } catch {
      status.dataset.state = 'error';
      status.textContent = 'Delivery could not be confirmed. Your text is still here. Check your connection before trying again.';
    } finally {
      clearTimeout(timeout);
      form.querySelectorAll('input, textarea, select').forEach(field => { field.disabled = false; });
      send.disabled = false;
    }
  });
  form.hidden = false;
  document.getElementById('feedback-unavailable').hidden = true;
})();
