const animalSelect = document.getElementById("animal-id");
const initialWeightInput = document.getElementById("InitialWeight");
const targetWeightInput = document.getElementById("TargetWeight");
const priceInput = document.getElementById("StartPricePerHead");
const durationInput = document.getElementById("ExpectedDurationDays");
const barnInsuranceRate = document.getElementById("barn-insurance-rate");
const barnInsuranceFee = document.getElementById("barn-insurance-fee");
const totalHeadsInput = document.getElementById("TotalHeads");
const registrationRows = document.getElementById("animal-registration-rows");
const registrationTemplate = document.getElementById("animal-registration-row-template");
const cycleImageInput = document.getElementById("cycle-image-input");
const cycleImagePreview = document.getElementById("cycle-image-preview");

if (animalSelect instanceof HTMLSelectElement
    && initialWeightInput instanceof HTMLInputElement
    && targetWeightInput instanceof HTMLInputElement
    && priceInput instanceof HTMLInputElement
    && durationInput instanceof HTMLInputElement
    && barnInsuranceFee) {
    animalSelect.addEventListener("change", () => {
        const selected = animalSelect.selectedOptions.item(0);
        if (!selected) {
            return;
        }

        initialWeightInput.value = selected.dataset.initialWeight ?? "";
        targetWeightInput.value = selected.dataset.targetWeight ?? "";
        priceInput.value = selected.dataset.price ?? "";
        durationInput.value = selected.dataset.duration ?? "";
        const insuranceRate = Number(selected.dataset.barnInsuranceRate) || 0;
        if (barnInsuranceRate) {
            barnInsuranceRate.textContent = new Intl.NumberFormat("ar-EG", { minimumFractionDigits: 2 }).format(insuranceRate);
        }
        updateBarnInsuranceFee();
    });
}

function updateBarnInsuranceFee() {
    const totalHeads = Number(document.getElementById("TotalHeads")?.value) || 0;
    const pricePerHead = Number(priceInput?.value) || 0;
    const rate = Number(animalSelect?.selectedOptions.item(0)?.dataset.barnInsuranceRate) || 0;
    const insured = document.getElementById("IsBarnInsured") instanceof HTMLInputElement
        ? document.getElementById("IsBarnInsured").checked
        : true;

    if (barnInsuranceFee) {
        const fee = insured ? (totalHeads * pricePerHead * rate / 100) : 0;
        barnInsuranceFee.textContent = fee > 0
            ? `قيمة التأمين المحسوبة: ${new Intl.NumberFormat("ar-EG", { minimumFractionDigits: 2 }).format(fee)} ج.م`
            : "";
        barnInsuranceFee.classList.toggle("hidden", fee <= 0);
    }
}

function syncAnimalRegistrationRows() {
    if (!(registrationRows instanceof HTMLElement)
        || !(registrationTemplate instanceof HTMLTemplateElement)
        || !(totalHeadsInput instanceof HTMLInputElement)) {
        return;
    }

    const maxHeads = Math.max(1, Number.parseInt(totalHeadsInput.max, 10) || 10000);
    const count = Math.max(1, Math.min(maxHeads, Number.parseInt(totalHeadsInput.value, 10) || 1));
    let rows = registrationRows.querySelectorAll("[data-registration-row]");
    while (rows.length > count) {
        rows[rows.length - 1].remove();
        rows = registrationRows.querySelectorAll("[data-registration-row]");
    }

    while (rows.length < count) {
        const index = rows.length;
        const html = registrationTemplate.innerHTML
            .replaceAll("__index__", String(index + 1))
            .replaceAll("__zero_index__", String(index));
        registrationRows.insertAdjacentHTML("beforeend", html);
        rows = registrationRows.querySelectorAll("[data-registration-row]");
    }

    rows.forEach((row, index) => {
        const registrationInput = row.querySelector('input[name^="AnimalRegistrationNumbers["]');
        const ageInput = row.querySelector('input[name^="AnimalAgeMonths["]');
        const genderSelect = row.querySelector('select[name^="AnimalGenders["]');
        const registrationLabel = registrationInput?.closest("label");
        if (registrationLabel) {
            registrationLabel.firstChild.textContent = `رقم الرأس ${index + 1} في سجلات الهيئة`;
        }
        if (registrationInput) {
            registrationInput.name = `AnimalRegistrationNumbers[${index}]`;
        }
        if (ageInput) {
            ageInput.name = `AnimalAgeMonths[${index}]`;
        }
        if (genderSelect) {
            genderSelect.name = `AnimalGenders[${index}]`;
        }
    });
}

priceInput?.addEventListener("input", updateBarnInsuranceFee);
totalHeadsInput?.addEventListener("input", () => {
    syncAnimalRegistrationRows();
    updateBarnInsuranceFee();
});
document.getElementById("IsBarnInsured")?.addEventListener("change", updateBarnInsuranceFee);
cycleImageInput?.addEventListener("change", () => {
    if (!(cycleImageInput instanceof HTMLInputElement) || !(cycleImagePreview instanceof HTMLImageElement)) {
        return;
    }

    const image = cycleImageInput.files?.item(0);
    if (!image) {
        cycleImagePreview.removeAttribute("src");
        cycleImagePreview.classList.add("hidden");
        return;
    }

    cycleImagePreview.src = URL.createObjectURL(image);
    cycleImagePreview.classList.remove("hidden");
});
syncAnimalRegistrationRows();
updateBarnInsuranceFee();

/** @param {HTMLElement} container */
function renumberRows(container) {
    const rows = container.querySelectorAll("[data-dynamic-row]");
    rows.forEach((row, index) => {
        row.querySelectorAll("input[data-property]").forEach((input) => {
            const property = input.dataset.property;
            input.name = container.id === "stage-rows"
                ? `Stages[${index}].${property}`
                : `VaccineNames[${index}]`;
            if (property === "StageOrder") {
                input.value = String(index + 1);
            }
        });
    });
}

document.querySelectorAll("button[data-add-row]").forEach((button) => {
    button.addEventListener("click", () => {
        const containerId = button.dataset.addRow;
        if (!containerId) {
            return;
        }

        const container = document.getElementById(containerId);
        if (!container) {
            return;
        }

        const templateId = container.id === "stage-rows" ? "stage-row-template" : "vaccine-row-template";
        const template = document.getElementById(templateId);
        if (!(template instanceof HTMLTemplateElement)) {
            return;
        }

        const index = container.querySelectorAll("[data-dynamic-row]").length;
        const rowHtml = template.innerHTML
            .replaceAll("__index__", String(index))
            .replaceAll("__order__", String(index + 1));
        container.insertAdjacentHTML("beforeend", rowHtml);
    });
});

document.addEventListener("click", (event) => {
    if (!(event.target instanceof Element)) {
        return;
    }

    const removeButton = event.target.closest("[data-remove-row]");
    if (!removeButton) {
        return;
    }

    const container = removeButton.closest("#stage-rows, #vaccine-rows");
    const row = removeButton.closest("[data-dynamic-row]");
    if (container && row) {
        row.remove();
        renumberRows(container);
    }
});

document.getElementById("create-cycle-form")?.addEventListener("submit", () => {
    syncAnimalRegistrationRows();
    document.querySelectorAll("#stage-rows, #vaccine-rows").forEach((container) => {
        renumberRows(container);
    });
});
