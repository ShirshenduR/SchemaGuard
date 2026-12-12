(() => {
    const form = document.getElementById("analysis-wizard");
    if (!form) return;

    const panels = [...form.querySelectorAll("[data-step-panel]")];
    const indicators = [...form.querySelectorAll("[data-step-indicator]")];
    const back = document.getElementById("wizard-back");
    const next = document.getElementById("wizard-next");
    const submit = document.getElementById("wizard-submit");
    const caption = document.getElementById("step-caption");
    let activeStep = 1;

    const updateReview = () => {
        for (const field of ["MigrationDirectory", "SourceDirectory", "RiskThreshold"]) {
            const input = document.getElementById(field);
            const target = document.querySelector(`[data-review="${field}"]`);
            if (target) target.textContent = input.value || "Not set";
        }
    };

    const render = () => {
        panels.forEach(panel => panel.classList.toggle(
            "d-none",
            Number(panel.dataset.stepPanel) !== activeStep));
        indicators.forEach(indicator => {
            const step = Number(indicator.dataset.stepIndicator);
            indicator.classList.toggle("active", step === activeStep);
            indicator.classList.toggle("complete", step < activeStep);
        });
        back.disabled = activeStep === 1;
        next.classList.toggle("d-none", activeStep === 3);
        submit.classList.toggle("d-none", activeStep !== 3);
        caption.textContent = `Step ${activeStep} of 3`;
        updateReview();
    };

    const validateCurrentStep = () => {
        const panel = panels.find(item => Number(item.dataset.stepPanel) === activeStep);
        const required = [...panel.querySelectorAll("[required]")];
        for (const input of required) {
            if (!input.value.trim() || !input.checkValidity()) {
                input.classList.add("is-invalid");
                input.focus();
                return false;
            }
            input.classList.remove("is-invalid");
        }
        return true;
    };

    next.addEventListener("click", () => {
        if (!validateCurrentStep()) return;
        activeStep = Math.min(3, activeStep + 1);
        render();
        document.getElementById("analysis-heading").scrollIntoView({
            behavior: "smooth",
            block: "start"
        });
    });

    back.addEventListener("click", () => {
        activeStep = Math.max(1, activeStep - 1);
        render();
    });

    indicators.forEach(indicator => indicator.addEventListener("click", () => {
        const step = Number(indicator.dataset.stepIndicator);
        if (step < activeStep) {
            activeStep = step;
            render();
        }
    }));

    document.querySelectorAll("[data-fill-path]").forEach(button => {
        button.addEventListener("click", () => {
            const input = document.getElementById(button.dataset.fillPath);
            input.value = button.dataset.path;
            input.dispatchEvent(new Event("input", { bubbles: true }));
            input.focus();
        });
    });

    form.addEventListener("input", updateReview);
    form.addEventListener("submit", event => {
        if (![1, 2, 3].every(step => {
            activeStep = step;
            return validateCurrentStep();
        })) {
            event.preventDefault();
            render();
            return;
        }
        const threshold = document.getElementById("RiskThreshold");
        if (Number(threshold.value) < 0 || Number(threshold.value) > 100) {
            event.preventDefault();
            activeStep = 3;
            render();
            threshold.classList.add("is-invalid");
            threshold.focus();
            return;
        }
        submit.disabled = true;
        submit.querySelector(".submit-label").textContent = "Analyzing…";
        submit.querySelector(".spinner-border").classList.remove("d-none");
    });

    render();
})();
