// Doppelsubmit-Schutz: Sobald ein Formular tatsächlich abgeschickt wird, werden seine
// Submit-Buttons gesperrt, damit Mehrfachklicks keine doppelten Anfragen auslösen.
// Der Timeout stellt sicher, dass der Button-Wert noch mit serialisiert wird und
// clientseitig abgelehnte Submits (jQuery Validation, preventDefault) nicht sperren.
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
