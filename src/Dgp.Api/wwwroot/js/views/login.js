import { api, auth } from '../api.js';
import { h, icon, mount, onSubmit } from '../ui.js';

/** Unified login and role entry (wireframe 4.9). Role routing happens after sign-in. */
export function loginView(root, onLoggedIn) {
  const error = h('div', { class: 'alert alert-danger py-2 small d-none', role: 'alert' });
  const form = onSubmit(h('form', { novalidate: true },
    h('div', { class: 'mb-3' },
      h('label', { class: 'form-label', for: 'username' }, 'University username'),
      h('input', { class: 'form-control form-control-lg', id: 'username', name: 'username', autocomplete: 'username', required: true, autofocus: true })),
    h('div', { class: 'mb-3' },
      h('label', { class: 'form-label', for: 'password' }, 'Password'),
      h('input', { class: 'form-control form-control-lg', id: 'password', name: 'password', type: 'password', autocomplete: 'current-password', required: true })),
    h('div', { class: 'form-check mb-3' },
      h('input', { class: 'form-check-input', type: 'checkbox', id: 'remember', name: 'remember' }),
      h('label', { class: 'form-check-label small', for: 'remember' }, 'Keep me signed in on this device')),
    error,
    h('button', { class: 'btn btn-brand btn-lg w-100', type: 'submit' }, icon('box-arrow-in-right', 'me-2'), 'Sign in')),
  async (fd) => {
    error.classList.add('d-none');
    try {
      // هنا أول شي يشتغل بعد ما المستخدم يضغط Sign in: نرسل اسم المستخدم والباسورد للسيرفر
      const result = await api.post('/api/auth/login', { username: fd.get('username'), password: fd.get('password') });
      auth.save(result, fd.get('remember') === 'on');
      onLoggedIn();
    } catch (err) {
      error.textContent = err.message;
      error.classList.remove('d-none');
    }
  });

  root.classList.remove('container-xl', 'py-3');
  mount(root, h('div', { class: 'login-wrap' },
    h('div', { class: 'card login-card shadow' },
      h('div', { class: 'card-body p-4' },
        h('div', { class: 'text-center mb-4' },
          h('img', { src: 'icons/fcit-kau-logo.png', alt: 'FCIT, King Abdulaziz University', class: 'login-logo mb-2' }),
          h('h1', { class: 'h4 mb-1' }, 'Digital Governance Platform'),
          h('div', { class: 'text-muted small' }, 'Technical Services · FCIT · King Abdulaziz University')),
        form,
        h('p', { class: 'text-muted small mt-3 mb-0 text-center' },
          'Students, Academic Staff and Technical Staff use the same sign-in. You will be taken to your own workspace.')))));

  return () => root.classList.add('container-xl', 'py-3');
}
