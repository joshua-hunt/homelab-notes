const form = document.querySelector('#form');
const input = document.querySelector('#text');
const list = document.querySelector('#notes');
const message = document.querySelector('#message');

async function api(path, options) {
  const response = await fetch(`/api/${path}`, options);
  if (!response.ok) {
    const body = await response.json().catch(() => ({}));
    throw new Error(body.error ?? `Request failed (${response.status})`);
  }
  return response.status === 204 ? null : response.json();
}

function renderNote(note) {
  const item = document.createElement('li');
  const text = document.createElement('span');
  // textContent, not innerHTML, so a note can't inject HTML into the page.
  text.textContent = note.text;

  const button = document.createElement('button');
  button.textContent = 'Delete';
  button.setAttribute('aria-label', `Delete note: ${note.text}`);
  button.addEventListener('click', () =>
    run(() => api(`notes/${note.id}`, { method: 'DELETE' })));

  item.append(text, button);
  return item;
}

async function refresh() {
  const notes = await api('notes');
  list.replaceChildren(...notes.map(renderNote));
  message.textContent = notes.length ? '' : 'No notes yet.';
}

async function run(action) {
  try {
    await action();
    await refresh();
  } catch (error) {
    message.textContent = error.message;
  }
}

form.addEventListener('submit', (event) => {
  event.preventDefault();
  run(async () => {
    await api('notes', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ text: input.value }),
    });
    form.reset();
  });
});

run(() => {});
