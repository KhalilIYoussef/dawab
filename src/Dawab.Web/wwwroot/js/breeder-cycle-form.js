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

const cycleForm = document.getElementById("create-cycle-form");
const clientValidationSummary = document.getElementById("client-validation-summary");
const touchedFields = new WeakSet();
let submitAttempted = false;
let liveErrorId = 0;

function getLiveErrorElement(field) {
    let error = field.parentElement?.querySelector(":scope > [data-live-error]");
    if (!error) {
        error = document.createElement("span");
        error.dataset.liveError = "";
        error.id = `cycle-live-error-${liveErrorId++}`;
        error.className = "mt-1 block text-xs text-red-600";
        error.setAttribute("aria-live", "polite");
        field.insertAdjacentElement("afterend", error);
    }

    const describedBy = (field.getAttribute("aria-describedby") ?? "").split(/\s+/).filter(Boolean);
    if (!describedBy.includes(error.id)) {
        describedBy.push(error.id);
        field.setAttribute("aria-describedby", describedBy.join(" "));
    }
    return error;
}

function nativeValidationMessage(field) {
    const validity = field.validity;
    if (validity.valid) return "";
    if (validity.valueMissing) return "هذا الحقل مطلوب.";
    if (validity.typeMismatch) return "أدخل قيمة بصيغة صحيحة.";
    if (validity.patternMismatch) return "تحقق من صيغة القيمة المدخلة.";
    if (validity.rangeUnderflow) return `القيمة يجب ألا تقل عن ${field.min}.`;
    if (validity.rangeOverflow) return `القيمة يجب ألا تزيد عن ${field.max}.`;
    if (validity.stepMismatch) return "أدخل قيمة رقمية صحيحة.";
    if (validity.badInput) return "أدخل قيمة صحيحة.";
    return "تحقق من القيمة المدخلة.";
}

function collectLiveValidationErrors() {
    const errors = new Map();
    if (!(cycleForm instanceof HTMLFormElement)) return errors;

    const setError = (field, message) => {
        if (field instanceof HTMLElement && message) errors.set(field, message);
    };

    cycleForm.querySelectorAll("input, select, textarea").forEach((field) => {
        if (field instanceof HTMLInputElement && (field.type === "hidden" || field.type === "checkbox")) return;
        const message = nativeValidationMessage(field);
        if (message) setError(field, message);
    });

    if (initialWeightInput instanceof HTMLInputElement
        && targetWeightInput instanceof HTMLInputElement
        && Number(initialWeightInput.value) > 0
        && Number(targetWeightInput.value) > 0
        && Number(targetWeightInput.value) <= Number(initialWeightInput.value)) {
        setError(targetWeightInput, "الوزن المستهدف يجب أن يكون أكبر من الوزن الحالي.");
    }

    const registrationInputs = [...(registrationRows?.querySelectorAll('input[name^="AnimalRegistrationNumbers["]') ?? [])];
    const registrationPattern = /^[A-Za-z0-9/-]{2,40}$/;
    const registrationValues = new Map();
    registrationInputs.forEach((field) => {
        const value = field.value.trim();
        if (value && !registrationPattern.test(value)) {
            setError(field, "رقم التسجيل يجب أن يتكون من 2 إلى 40 حرفاً أو رقماً أو شرطة.");
        }
        if (value) {
            const normalized = value.toLocaleLowerCase();
            if (registrationValues.has(normalized)) {
                setError(field, "لا يمكن تكرار رقم التسجيل البيطري في نفس الدورة.");
                setError(registrationValues.get(normalized), "لا يمكن تكرار رقم التسجيل البيطري في نفس الدورة.");
            } else {
                registrationValues.set(normalized, field);
            }
        }
    });

    const stageRows = document.querySelectorAll("#stage-rows [data-dynamic-row]");
    stageRows.forEach((row) => {
        const stageName = row.querySelector('[data-property="StageName"]');
        if (!stageName?.value.trim()) return;
        if (stageName.value.length > 100) setError(stageName, "اسم المرحلة يجب ألا يتجاوز 100 حرف.");
        row.querySelectorAll('input[type="number"]').forEach((field) => {
            if (field.value !== "" && Number(field.value) < 0) setError(field, "لا يمكن أن تكون كمية العلف سالبة.");
        });
    });

    const contractInput = cycleForm.querySelector('input[name="contractImages"]');
    if (contractInput instanceof HTMLInputElement) {
        const files = [...(contractInput.files ?? [])];
        if (files.length < 1 || files.length > 8) {
            setError(contractInput, "ارفع من صورة واحدة إلى 8 صور لصفحات العقد.");
        } else if (files.some((file) => file.size > 2_500_000 || !isSupportedImage(file))) {
            setError(contractInput, "كل صورة عقد يجب أن تكون JPG أو PNG أو WebP وبحجم لا يتجاوز 2.5 ميجابايت.");
        }
    }

    if (cycleImageInput instanceof HTMLInputElement && cycleImageInput.files?.length) {
        const file = cycleImageInput.files[0];
        if (file.size > 5 * 1024 * 1024 || !isSupportedImage(file)) {
            setError(cycleImageInput, "الصورة يجب أن تكون JPG أو PNG أو WebP وبحجم لا يتجاوز 5 ميجابايت.");
        }
    }

    return errors;
}

function isSupportedImage(file) {
    const supportedTypes = ["image/jpeg", "image/png", "image/webp"];
    const supportedExtensions = /\.(jpe?g|png|webp)$/i;
    return supportedTypes.includes(file.type) || supportedExtensions.test(file.name);
}

function renderLiveValidation(errors, showAll = false) {
    if (!(cycleForm instanceof HTMLFormElement)) return;
    const fields = cycleForm.querySelectorAll('input:not([type="hidden"]):not([type="checkbox"]), select, textarea');
    fields.forEach((field) => {
        const message = errors.get(field) ?? "";
        const shouldShow = showAll || touchedFields.has(field);
        let errorElement = field.parentElement?.querySelector(":scope > [data-live-error]");
        if (shouldShow && message && !errorElement) {
            errorElement = getLiveErrorElement(field);
        }
        if (errorElement) errorElement.textContent = shouldShow ? message : "";
        field.setAttribute("aria-invalid", shouldShow && message ? "true" : "false");
        field.classList.toggle("border-red-500", shouldShow && Boolean(message));
        field.classList.toggle("focus:border-red-500", shouldShow && Boolean(message));
    });

    if (clientValidationSummary instanceof HTMLElement) {
        const messages = [...new Set([...errors.values()])];
        clientValidationSummary.textContent = showAll && messages.length
            ? `راجع البيانات التالية: ${messages.join(" ")}`
            : "";
        clientValidationSummary.classList.toggle("hidden", !(showAll && messages.length));
    }
}

function refreshLiveValidation(changedField) {
    if (changedField instanceof HTMLElement) touchedFields.add(changedField);
    const errors = collectLiveValidationErrors();
    renderLiveValidation(errors, submitAttempted);
}

if (cycleForm instanceof HTMLFormElement) {
    cycleForm.addEventListener("input", (event) => refreshLiveValidation(event.target));
    cycleForm.addEventListener("change", (event) => refreshLiveValidation(event.target));
    cycleForm.addEventListener("focusout", (event) => refreshLiveValidation(event.target));
    cycleForm.addEventListener("submit", (event) => {
        syncAnimalRegistrationRows();
        document.querySelectorAll("#stage-rows, #vaccine-rows").forEach((container) => {
            renumberRows(container);
        });
        submitAttempted = true;
        const errors = collectLiveValidationErrors();
        renderLiveValidation(errors, true);
        if (errors.size > 0) {
            event.preventDefault();
            const firstInvalidField = errors.keys().next().value;
            firstInvalidField?.focus();
            firstInvalidField?.scrollIntoView({ behavior: "smooth", block: "center" });
        }
    });
}
