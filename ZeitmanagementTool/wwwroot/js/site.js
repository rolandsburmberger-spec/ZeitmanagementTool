// Nach einem serverseitigen Validierungsfehler die erste Fehlermeldung in den sichtbaren
// Bereich scrollen – sonst wirkt ein abgelehnter Submit wie "gespeichert".
document.addEventListener('DOMContentLoaded', function () {
    var fehler = document.querySelector('.validation-summary-errors, .field-validation-error, .input-validation-error');
    if (fehler) {
        fehler.scrollIntoView({ block: 'center', behavior: 'smooth' });
    }
});

// Doppelsubmit-Schutz: Sobald ein Formular tatsächlich abgeschickt wird, werden seine
// Submit-Buttons gesperrt, damit Mehrfachklicks keine doppelten Anfragen auslösen.
// Der Timeout stellt sicher, dass der Button-Wert noch mit serialisiert wird und
// clientseitig abgelehnte Submits (jQuery Validation, preventDefault) nicht sperren.
// Pflichtfeld-Marker: Labels von Required-Feldern bekommen einen roten Stern,
// damit man vor dem Absenden sieht, welche Felder erforderlich sind.
document.addEventListener('DOMContentLoaded', function () {
    document.querySelectorAll('label[for]').forEach(function (label) {
        var field = document.getElementById(label.htmlFor);
        if (!field) {
            return;
        }
        if (field.type === 'checkbox' || field.type === 'radio' || field.type === 'hidden') {
            return;
        }
        if (field.hasAttribute('data-val-required') || field.hasAttribute('required')) {
            var marker = document.createElement('span');
            marker.className = 'required-marker';
            marker.setAttribute('aria-hidden', 'true');
            marker.textContent = '*';
            label.appendChild(marker);
        }
    });
});

document.addEventListener('submit', function (e) {
    var form = e.target;
    if (!(form instanceof HTMLFormElement)) {
        return;
    }

    window.setTimeout(function () {
        if (e.defaultPrevented) {
            return;
        }

        form.querySelectorAll('button[type="submit"], input[type="submit"]').forEach(function (btn) {
            btn.disabled = true;
            if (btn.tagName === 'BUTTON' && btn.dataset.savingText) {
                btn.textContent = btn.dataset.savingText;
            }
        });
    }, 0);
});
