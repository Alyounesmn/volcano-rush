// Island map: a place button shows its picture.
const place = document.getElementById('place');
const caption = document.querySelector('.view figcaption');
const pins = [...document.querySelectorAll('.pin')];
for (const pin of pins) {
  pin.addEventListener('click', () => {
    pins.forEach(p => p.setAttribute('aria-pressed', String(p === pin)));
    place.src = `images/${pin.dataset.img}.jpg`;
    place.alt = `${pin.textContent}. ${pin.dataset.text}`;
    caption.querySelector('strong').textContent = pin.textContent;
    caption.querySelector('span').textContent = pin.dataset.text;
  });
}

// Enlarge a picture. Escape, Close or a click outside closes it.
const zoom = document.getElementById('zoom');
const big = zoom.querySelector('img');
document.querySelectorAll('.shot').forEach(button => button.addEventListener('click', () => {
  const img = button.querySelector('img');
  big.src = img.src;
  big.alt = img.alt;
  zoom.showModal();
}));
zoom.addEventListener('click', e => { if (e.target === zoom) zoom.close(); });
