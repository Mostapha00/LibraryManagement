// Library Desk: small touches on top of server-rendered pages.
// Every feature here is optional; without JavaScript the app works exactly the same.
(function () {
    'use strict';

    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    const store = {
        get(key) { try { return localStorage.getItem(key); } catch (e) { return null; } },
        set(key, value) { try { localStorage.setItem(key, value); } catch (e) { /* private mode */ } }
    };
    const $ = (selector, root = document) => root.querySelector(selector);
    const $$ = (selector, root = document) => Array.from(root.querySelectorAll(selector));

    // ----- Accessible validation (kept from the original) -----
    $$('[data-valmsg-for]').forEach((message) => {
        const control = document.getElementsByName(message.dataset.valmsgFor)[0];
        if (!control) return;
        message.id = `${control.id}-error`;
        control.setAttribute('aria-describedby', message.id);
        if (message.classList.contains('field-validation-error')) control.setAttribute('aria-invalid', 'true');
    });
    const validationSummary = $('.validation-summary-errors');
    if (validationSummary) {
        validationSummary.setAttribute('tabindex', '-1');
        validationSummary.focus();
    }

    // ----- Reading lamp (day / night theme) -----
    const root = document.documentElement;
    const lamp = $('[data-theme-toggle]');
    const systemNight = window.matchMedia('(prefers-color-scheme: dark)');
    const isNight = () => root.dataset.theme ? root.dataset.theme === 'night' : systemNight.matches;
    const syncLamp = () => {
        if (!lamp) return;
        const night = isNight();
        lamp.setAttribute('aria-pressed', String(night));
        $('.lamp-label', lamp).textContent = night ? 'Day light' : 'Night lamp';
    };
    if (lamp) {
        lamp.addEventListener('click', () => {
            const next = isNight() ? 'day' : 'night';
            root.dataset.theme = next;
            store.set('ld-theme', next);
            syncLamp();
        });
        systemNight.addEventListener?.('change', syncLamp);
        syncLamp();
    }

    // ----- Toast: dismiss button + pause on hover -----
    $$('[data-toast]').forEach((toast) => {
        const close = () => toast.classList.add('is-gone');
        $('[data-toast-close]', toast)?.addEventListener('click', close);
    });

    // ----- Find-anything palette (Ctrl+K or /) -----
    const palette = $('#palette');
    if (palette && typeof palette.showModal === 'function') {
        const input = $('#palette-input', palette);
        const searchRow = $('[data-search]', palette);
        const searchTerm = $('[data-search-term]', palette);
        const links = $$('li[data-href]', palette);
        let active = -1;

        const visibleItems = () => $$('li[role="option"]', palette).filter((li) => !li.hidden);
        const highlight = (index) => {
            const items = visibleItems();
            items.forEach((li) => li.removeAttribute('aria-selected'));
            if (!items.length) { active = -1; input.removeAttribute('aria-activedescendant'); return; }
            active = (index + items.length) % items.length;
            const item = items[active];
            item.setAttribute('aria-selected', 'true');
            if (!item.id) item.id = `palette-option-${Math.random().toString(36).slice(2, 8)}`;
            input.setAttribute('aria-activedescendant', item.id);
            item.scrollIntoView({ block: 'nearest' });
        };
        const filter = () => {
            const term = input.value.trim().toLowerCase();
            links.forEach((li) => { li.hidden = term !== '' && !li.dataset.keys.includes(term); });
            searchRow.hidden = term === '';
            searchTerm.textContent = input.value.trim();
            highlight(0);
        };
        const choose = (li) => {
            if (!li || li.hasAttribute('data-search')) { $('form', palette).requestSubmit(); return; }
            window.location.href = li.dataset.href;
        };
        const open = () => {
            if (palette.open) return;
            input.value = '';
            filter();
            palette.showModal();
            input.focus();
        };

        $$('[data-open-palette]').forEach((button) => button.addEventListener('click', open));
        input.addEventListener('input', filter);
        input.addEventListener('keydown', (event) => {
            if (event.key === 'ArrowDown') { event.preventDefault(); highlight(active + 1); }
            if (event.key === 'ArrowUp') { event.preventDefault(); highlight(active - 1); }
            if (event.key === 'Enter') {
                const item = visibleItems()[active];
                if (item && !item.hasAttribute('data-search')) { event.preventDefault(); choose(item); }
                else if (!input.value.trim()) event.preventDefault();
            }
        });
        palette.addEventListener('click', (event) => {
            const li = event.target.closest('li[role="option"]');
            if (li) { choose(li); return; }
            if (event.target === palette) palette.close(); // click on the backdrop
        });
        palette.addEventListener('mousemove', (event) => {
            const li = event.target.closest('li[role="option"]');
            if (li) highlight(visibleItems().indexOf(li));
        });

        document.addEventListener('keydown', (event) => {
            const typing = event.target.closest?.('input, textarea, select, [contenteditable="true"]');
            if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
                event.preventDefault();
                open();
            } else if (event.key === '/' && !typing && !palette.open) {
                event.preventDefault();
                const pageSearch = $('[data-page-search]');
                if (pageSearch) { pageSearch.focus(); pageSearch.select(); } else open();
            }
        });
    }

    // ----- Books: covers / ledger switch -----
    const catalogue = $('[data-view-root]');
    if (catalogue) {
        const toggle = $('[data-view-toggle]', catalogue);
        const apply = (view) => {
            catalogue.dataset.view = view;
            $$('[data-view-option]', toggle).forEach((b) => b.setAttribute('aria-pressed', String(b.dataset.viewOption === view)));
        };
        toggle.hidden = false;
        apply(store.get('ld-books-view') === 'ledger' ? 'ledger' : 'covers');
        toggle.addEventListener('click', (event) => {
            const button = event.target.closest('[data-view-option]');
            if (!button) return;
            apply(button.dataset.viewOption);
            store.set('ld-books-view', button.dataset.viewOption);
        });
    }

    // ----- Books: filters apply as soon as they change -----
    $$('form[data-autosubmit]').forEach((form) => {
        $$('select, input[type="checkbox"]', form).forEach((control) =>
            control.addEventListener('change', () => form.requestSubmit()));
    });

    // ----- Live previews while filling in forms -----
    const bindText = (input, target, fallback, transform = (v) => v) => {
        if (!input || !target) return;
        const update = () => { target.textContent = transform(input.value.trim()) || fallback; };
        input.addEventListener('input', update);
        input.addEventListener('change', update);
        update();
    };
    const hash = (text) => Array.from(text).reduce((sum, ch) => (sum * 31 + ch.charCodeAt(0)) >>> 0, 7);
    const initialsOf = (name) => name.split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0].toUpperCase()).join('');

    const coverForm = $('[data-cover-form]');
    const cover = $('.preview-pane [data-cover]');
    if (coverForm && cover) {
        const title = $('#Title', coverForm);
        const category = $('#CategoryId', coverForm);
        bindText(title, $('[data-preview-title]', cover), "Your book's title");
        bindText($('#Author', coverForm), $('[data-preview-author]', cover), 'The author');
        const categoryLabel = $('[data-preview-category]', cover);
        const syncCategory = () => {
            const option = category.options[category.selectedIndex];
            categoryLabel.textContent = category.value ? option.text : 'Category';
        };
        category?.addEventListener('change', syncCategory);
        if (category) syncCategory();
        // New books pick a colour from their title, so every cover looks different.
        if (cover.closest('[data-retone]') && title) {
            const retone = () => {
                cover.className = cover.className.replace(/\btone-\d\b/, `tone-${hash(title.value.trim() || 'book') % 6}`);
            };
            title.addEventListener('input', retone);
            retone();
        }
    }

    // ----- Book form: cover photo (live preview, drag and drop, shrink big photos) -----
    const photoInput = $('[data-photo-input]');
    if (photoInput) {
        const maxBytes = 5 * 1024 * 1024;
        const drop = $('[data-photo-drop]');
        const nameLabel = $('[data-photo-name]', drop);
        const defaultLabel = nameLabel.textContent;
        const remove = $('[data-photo-remove]');
        const previewCover = $('.preview-pane [data-cover]');
        const savedPhoto = $('img[data-cover-photo]', previewCover || document)?.getAttribute('src') || null;
        let objectUrl = null;

        const showPhoto = (src) => {
            if (!previewCover) return;
            let img = $('img[data-cover-photo]', previewCover);
            if (!src) { img?.remove(); previewCover.classList.remove('has-photo'); return; }
            if (!img) {
                img = document.createElement('img');
                img.className = 'cover-photo';
                img.alt = '';
                img.setAttribute('data-cover-photo', '');
                previewCover.prepend(img);
            }
            img.src = src;
            previewCover.classList.add('has-photo');
        };
        const reset = (message) => {
            photoInput.value = '';
            nameLabel.textContent = message || defaultLabel;
            showPhoto(remove?.checked ? null : savedPhoto);
        };
        // Phone photos are often several MB; a cover never needs more than ~900px wide.
        const shrink = async (file) => {
            if (file.type === 'image/gif' || file.size < 400 * 1024 || typeof createImageBitmap !== 'function') return file;
            try {
                const bitmap = await createImageBitmap(file);
                const scale = Math.min(1, 900 / bitmap.width, 1350 / bitmap.height);
                const canvas = document.createElement('canvas');
                canvas.width = Math.max(1, Math.round(bitmap.width * scale));
                canvas.height = Math.max(1, Math.round(bitmap.height * scale));
                const context = canvas.getContext('2d');
                context.fillStyle = '#ffffff'; // transparent PNGs get a white page, not black
                context.fillRect(0, 0, canvas.width, canvas.height);
                context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
                bitmap.close?.();
                const blob = await new Promise((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.86));
                if (!blob || blob.size >= file.size) return file;
                return new File([blob], file.name.replace(/\.[^.]+$/, '') + '.jpg', { type: 'image/jpeg' });
            } catch (e) {
                return file;
            }
        };

        photoInput.addEventListener('change', async () => {
            if (objectUrl) { URL.revokeObjectURL(objectUrl); objectUrl = null; }
            const file = photoInput.files[0];
            if (!file) { reset(); return; }
            if (!/^image\/(jpeg|png|webp|gif)$/.test(file.type)) { reset('That file is not a JPEG, PNG, WebP or GIF picture. Choose another.'); return; }
            nameLabel.textContent = 'Preparing the photo…';
            const ready = await shrink(file);
            if (ready !== file && typeof DataTransfer === 'function') {
                const list = new DataTransfer();
                list.items.add(ready);
                photoInput.files = list.files;
            }
            if (ready.size > maxBytes) { reset('That photo is over 5 MB. Choose a smaller one.'); return; }
            nameLabel.textContent = `${file.name} · ${Math.max(1, Math.round(ready.size / 1024))} KB`;
            if (remove) remove.checked = false;
            objectUrl = URL.createObjectURL(ready);
            showPhoto(objectUrl);
        });
        remove?.addEventListener('change', () => {
            if (remove.checked) { photoInput.value = ''; nameLabel.textContent = defaultLabel; showPhoto(null); }
            else showPhoto(savedPhoto);
        });
        ['dragenter', 'dragover'].forEach((type) => drop.addEventListener(type, (event) => {
            event.preventDefault();
            drop.classList.add('is-dragging');
        }));
        ['dragleave', 'drop'].forEach((type) => drop.addEventListener(type, () => drop.classList.remove('is-dragging')));
        drop.addEventListener('drop', (event) => {
            event.preventDefault();
            if (!event.dataTransfer?.files?.length) return;
            photoInput.files = event.dataTransfer.files;
            photoInput.dispatchEvent(new Event('change'));
        });
    }

    const cardForm = $('[data-card-form]');
    if (cardForm) {
        const card = $('.preview-pane .library-card');
        const name = $('#FullName', cardForm);
        bindText(name, $('[data-preview-fullname]', card), "Reader's name");
        bindText(name, $('[data-preview-initials]', card), '?', initialsOf);
        bindText($('#Email', cardForm), $('[data-preview-email]', card), 'reader@example.com');
    }

    const labelForm = $('[data-label-form]');
    if (labelForm) {
        bindText($('#Name', labelForm), $('[data-preview-name]'), 'New category');
        bindText($('#Description', labelForm), $('[data-preview-desc]'), '');
    }

    // ----- Loans: quick due dates + slip preview -----
    const toIso = (date) => {
        const local = new Date(date.getTime() - date.getTimezoneOffset() * 60000);
        return local.toISOString().slice(0, 10);
    };
    const parseIso = (value) => {
        const [y, m, d] = (value || '').split('-').map(Number);
        return y ? new Date(y, m - 1, d) : null;
    };
    const fmt = (date, opts) => date.toLocaleDateString('en-GB', opts);

    $$('[data-loan-dates]').forEach((group) => {
        const borrowed = $('#BorrowedOn', group);
        const due = $('#DueOn', group);
        const chips = $('[data-due-chips]', group);
        if (!borrowed || !due || !chips) return;
        chips.hidden = false;
        const markChip = () => {
            const start = parseIso(borrowed.value);
            const end = parseIso(due.value);
            const days = start && end ? Math.round((end - start) / 86400000) : null;
            $$('button', chips).forEach((b) => b.setAttribute('aria-pressed', String(Number(b.dataset.days) === days)));
        };
        chips.addEventListener('click', (event) => {
            const button = event.target.closest('button[data-days]');
            if (!button) return;
            const start = parseIso(borrowed.value) || new Date();
            start.setDate(start.getDate() + Number(button.dataset.days));
            due.value = toIso(start);
            due.dispatchEvent(new Event('change', { bubbles: true }));
        });
        borrowed.addEventListener('change', markChip);
        due.addEventListener('change', markChip);
        markChip();
    });

    const loanForm = $('[data-loan-form]');
    const slip = $('.slip-preview');
    if (loanForm && slip) {
        const book = $('#BookId', loanForm);
        const member = $('#MemberId', loanForm);
        const borrowed = $('#BorrowedOn', loanForm);
        const due = $('#DueOn', loanForm);
        const optionText = (select, fallback) => (select && select.value ? select.options[select.selectedIndex].text : fallback);
        const update = () => {
            $('[data-slip-book]', slip).textContent = optionText(book, 'Choose a book');
            $('[data-slip-member]', slip).textContent = optionText(member, 'someone');
            const start = parseIso(borrowed?.value);
            const end = parseIso(due?.value);
            if (start) $('[data-slip-borrowed]', slip).textContent = fmt(start, { day: 'numeric', month: 'short' });
            if (end) {
                const stamp = $('[data-slip-due]', slip);
                stamp.textContent = fmt(end, { day: 'numeric', month: 'short', year: 'numeric' });
                if (!reduceMotion) { stamp.classList.remove('is-stamped'); void stamp.offsetWidth; stamp.classList.add('is-stamped'); }
            }
            if (start && end) {
                const days = Math.round((end - start) / 86400000);
                $('[data-slip-length]', slip).textContent = days < 0 ? 'The due date is before the borrowing date' : days === 0 ? 'Due back the same day' : `${days} ${days === 1 ? 'day' : 'days'} to read it`;
            }
        };
        [book, member, borrowed, due].forEach((el) => el?.addEventListener('change', update));
        update();
    }

    // ----- Return: stamp the slip, then submit -----
    const stampForm = $('[data-stamp-form]');
    const desk = $('[data-return-desk]');
    if (stampForm && desk && !reduceMotion) {
        let stamped = false;
        stampForm.addEventListener('submit', (event) => {
            if (stamped) return;
            event.preventDefault();
            stamped = true;
            desk.classList.add('is-stamping');
            $('button[type="submit"]', stampForm).disabled = true;
            window.setTimeout(() => HTMLFormElement.prototype.submit.call(stampForm), 700);
        });
    }

    // ----- Book page: open the cover to the title page -----
    const stage = $('[data-book-stage]');
    if (stage) {
        const toggle = $('[data-open-book]', stage);
        const setOpen = (open) => {
            stage.classList.toggle('is-open', open);
            toggle.setAttribute('aria-pressed', String(open));
            toggle.textContent = open ? 'Close the book' : 'Open the book';
        };
        toggle.hidden = false;
        toggle.addEventListener('click', () => setOpen(!stage.classList.contains('is-open')));
        $('.book-front', stage)?.addEventListener('click', () => setOpen(!stage.classList.contains('is-open')));
    }

    // ----- Member page: turn the library card over -----
    $$('[data-flip-card]').forEach((card) => {
        const button = $('[data-flip-button]', card);
        const flip = () => {
            const flipped = card.classList.toggle('is-flipped');
            button.setAttribute('aria-pressed', String(flipped));
            button.textContent = flipped ? 'Turn it back' : 'Turn the card over';
        };
        button.hidden = false;
        button.addEventListener('click', flip);
        $('.flip-inner', card).addEventListener('click', flip);
    });

    // ----- A small burst of book spines when something good happens -----
    const toast = $('[data-toast]');
    if (toast && !reduceMotion && typeof Element.prototype.animate === 'function'
        && /return|loan recorded|added|issued/i.test(toast.textContent)) {
        const colours = ['#0f8b8d', '#f2a541', '#34508f', '#c2463d', '#5a4a96', '#1e2a44'];
        window.setTimeout(() => {
            const box = toast.getBoundingClientRect();
            for (let i = 0; i < 16; i++) {
                const piece = document.createElement('span');
                piece.className = 'burst-piece';
                piece.style.background = colours[i % colours.length];
                piece.style.left = `${box.left + 26}px`;
                piece.style.top = `${box.top + box.height / 2}px`;
                document.body.appendChild(piece);
                const angle = (Math.PI * 2 * i) / 16 + Math.random() * .4;
                const distance = 60 + Math.random() * 70;
                piece.animate([
                    { transform: 'translate(0, 0) rotate(0deg) scale(.6)', opacity: 1 },
                    { transform: `translate(${Math.cos(angle) * distance}px, ${Math.sin(angle) * distance + 40}px) rotate(${Math.random() * 540 - 270}deg) scale(1)`, opacity: 0 }
                ], { duration: 900 + Math.random() * 400, easing: 'cubic-bezier(.2,.7,.3,1)', fill: 'forwards' })
                    .finished.then(() => piece.remove());
            }
        }, 450);
    }

    // ----- Dashboard: totals count up once -----
    if (!reduceMotion) {
        $$('[data-count]').forEach((el) => {
            const target = Number(el.dataset.count);
            if (!Number.isFinite(target) || target <= 0) return;
            const start = performance.now();
            const duration = Math.min(900, 300 + target * 40);
            const tick = (now) => {
                const t = Math.min(1, (now - start) / duration);
                el.textContent = String(Math.round(target * (1 - Math.pow(1 - t, 3))));
                if (t < 1) requestAnimationFrame(tick);
            };
            el.textContent = '0';
            requestAnimationFrame(tick);
        });
    }
})();

(() => {
    const toggle = document.querySelector('.menu-toggle');
    function apply(collapsed) {
        document.body.classList.toggle('compact', collapsed);
        toggle.setAttribute('aria-expanded', String(!collapsed));
    }
    try { apply((localStorage.getItem('libra-nav') ?? (innerWidth <= 800 ? '1' : '0')) === '1'); } catch {}
    toggle.onclick = () => {
        apply(!document.body.classList.contains('compact'));
        try { localStorage.setItem('libra-nav', document.body.classList.contains('compact') ? '1' : '0'); } catch {}
    };
    document.addEventListener('submit', e => {
        if (!e.defaultPrevented) e.target.setAttribute('aria-busy', 'true');
    });
    window.addEventListener('pageshow', () => document.querySelectorAll('form[aria-busy]').forEach(f => f.removeAttribute('aria-busy')));
})();

document.querySelectorAll('[data-code]').forEach(node => {
    const qr = qrcode(0, 'M');
    qr.addData(node.dataset.code);
    qr.make();
    node.innerHTML = qr.createSvgTag(5, 20);
});
