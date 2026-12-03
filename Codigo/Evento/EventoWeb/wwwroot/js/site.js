// Please see documentation at https://docs.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

(function () {
    "use strict";

    function destacarMenuLateralAtivo() {
        const currentPath = window.location.pathname.toLowerCase();
        const currentSearch = window.location.search.toLowerCase();
        const navLinks = document.querySelectorAll(".offcanvas-body .nav-link.opcao");

        navLinks.forEach(function (link) {
            const href = link.getAttribute("href");
            if (!href || href === "#") return;

            const parts = href.split("?");
            const linkPath = parts[0].toLowerCase();
            const linkSearch = parts.length > 1 ? "?" + parts[1].toLowerCase() : "";

            if (linkPath === currentPath && (linkSearch === "" || linkSearch === currentSearch)) {
                link.classList.add("active-opcao");
            }
        });
    }

    function formatarDecimalPtBr(valorBruto) {
        const digitos = (valorBruto || "").replace(/\D/g, "");
        if (!digitos) {
            return "0,00";
        }
        return (parseFloat(digitos) / 100).toFixed(2).replace(".", ",");
    }

    function parseDecimalPtBr(valorTexto) {
        return parseFloat((valorTexto || "0,00").replace(/\./g, "").replace(",", "."));
    }

    function validarRegraZero(campoTela, campoReal) {
        const zeroWhenSelector = campoTela.getAttribute("data-decimal-zero-when");
        if (!zeroWhenSelector) return true;

        const gatilho = document.querySelector(zeroWhenSelector);
        const msgTargetSelector = campoTela.getAttribute("data-decimal-msg-target");
        const msgTarget = msgTargetSelector ? document.querySelector(msgTargetSelector) : null;
        const msgErro = campoTela.getAttribute("data-decimal-zero-msg") || "O valor deve ser 0,00.";
        const valorNumerico = parseDecimalPtBr(campoReal.value);

        if (gatilho && gatilho.checked && !isNaN(valorNumerico) && valorNumerico > 0) {
            if (msgTarget) {
                msgTarget.textContent = msgErro;
            }
            return false;
        }

        if (msgTarget && msgTarget.textContent === msgErro) {
            msgTarget.textContent = "";
        }
        return true;
    }

    function inicializarCamposDecimais() {
        const camposTela = document.querySelectorAll("[data-decimal-target]");
        const formulariosValidados = new Set();

        camposTela.forEach(function (campoTela) {
            const targetSelector = campoTela.getAttribute("data-decimal-target");
            const campoReal = targetSelector ? document.querySelector(targetSelector) : null;
            if (!campoReal) return;

            if (!campoReal.value) {
                campoReal.value = campoTela.value || "0,00";
            }

            campoTela.addEventListener("input", function (e) {
                const valorFormatado = formatarDecimalPtBr(e.target.value);
                e.target.value = valorFormatado;
                campoReal.value = valorFormatado;
                validarRegraZero(campoTela, campoReal);
            });

            const form = campoTela.closest("form");
            if (form && campoTela.hasAttribute("data-decimal-zero-when") && !formulariosValidados.has(form)) {
                formulariosValidados.add(form);
                form.addEventListener("submit", function (e) {
                    const camposDoForm = form.querySelectorAll("[data-decimal-target][data-decimal-zero-when]");
                    for (const campo of camposDoForm) {
                        const realSel = campo.getAttribute("data-decimal-target");
                        const realEl = realSel ? document.querySelector(realSel) : null;
                        if (realEl && !validarRegraZero(campo, realEl)) {
                            e.preventDefault();
                            campo.focus();
                            break;
                        }
                    }
                });
            }
        });
    }

    function inicializarSwitchesCondicionais() {
        const switches = document.querySelectorAll("[data-switch-hidden]");

        switches.forEach(function (checkbox) {
            const hiddenSelector = checkbox.getAttribute("data-switch-hidden");
            const hiddenEl = hiddenSelector ? document.querySelector(hiddenSelector) : null;
            const lockInputSel = checkbox.getAttribute("data-lock-input");
            const lockGroupSel = checkbox.getAttribute("data-lock-group");
            const lockWhen = checkbox.getAttribute("data-lock-when") || "checked";
            const clearOnLock = checkbox.getAttribute("data-clear-on-lock") === "true";
            const msgSel = checkbox.getAttribute("data-msg-target");

            const lockInput = lockInputSel ? document.querySelector(lockInputSel) : null;
            const lockGroup = lockGroupSel ? document.querySelector(lockGroupSel) : null;
            const msgEl = msgSel ? document.querySelector(msgSel) : null;

            function sincronizar(limparAoBloquear) {
                if (hiddenEl) {
                    hiddenEl.value = checkbox.checked ? "1" : "0";
                }

                const bloqueado = lockWhen === "unchecked" ? !checkbox.checked : checkbox.checked;
                if (lockInput) {
                    lockInput.readOnly = bloqueado;
                }
                if (lockGroup) {
                    lockGroup.classList.toggle("ds-input-locked", bloqueado);
                }

                if (bloqueado && limparAoBloquear && clearOnLock && lockInput) {
                    lockInput.value = "0,00";
                    const decimalTargetSel = lockInput.getAttribute("data-decimal-target");
                    const decimalTarget = decimalTargetSel ? document.querySelector(decimalTargetSel) : null;
                    if (decimalTarget) {
                        decimalTarget.value = "0,00";
                    }
                    if (msgEl) {
                        msgEl.textContent = "";
                    }
                } else if (lockInput && lockInput.hasAttribute("data-decimal-target")) {
                    const decimalTargetSel = lockInput.getAttribute("data-decimal-target");
                    const decimalTarget = decimalTargetSel ? document.querySelector(decimalTargetSel) : null;
                    if (decimalTarget) {
                        validarRegraZero(lockInput, decimalTarget);
                    }
                }
            }

            checkbox.addEventListener("change", function () {
                sincronizar(true);
            });
            sincronizar(false);
        });
    }

    function inicializarDataTablesDesignSystem() {
        if (!window.jQuery || !window.jQuery.fn || !window.jQuery.fn.DataTable) return;
        const $ = window.jQuery;

        document.querySelectorAll('table[data-ds-datatable="true"]').forEach(function (tabela) {
            if ($.fn.DataTable.isDataTable(tabela)) return;

            const totalColunas = tabela.querySelectorAll("thead th").length;
            const naoOrdenaveis = (tabela.getAttribute("data-non-orderable-cols") || "")
                .split(",")
                .map(function (item) { return parseInt(item.trim(), 10); })
                .filter(function (num) { return !isNaN(num); });

            const ordenaveis = [];
            for (let i = 0; i < totalColunas; i++) {
                if (!naoOrdenaveis.includes(i)) {
                    ordenaveis.push(i);
                }
            }

            const orderCol = parseInt(tabela.getAttribute("data-order-col") || "0", 10);
            const orderDir = tabela.getAttribute("data-order-dir") || "asc";
            const langUrl = tabela.getAttribute("data-language-url") || "";
            const searchPlaceholder = tabela.getAttribute("data-search-placeholder") || "Buscar registros...";

            const columnDefs = [];
            if (ordenaveis.length > 0) {
                columnDefs.push({ orderable: true, targets: ordenaveis });
            }
            if (naoOrdenaveis.length > 0) {
                columnDefs.push({ orderable: false, targets: naoOrdenaveis });
            }

            $(tabela).DataTable({
                columnDefs: columnDefs,
                searching: true,
                ordering: true,
                paging: true,
                order: [[isNaN(orderCol) ? 0 : orderCol, orderDir]],
                language: {
                    url: langUrl,
                    search: "",
                    searchPlaceholder: searchPlaceholder
                }
            });
        });
    }

    window.BoraLaDS = {
        formatarDecimalPtBr: formatarDecimalPtBr,
        parseDecimalPtBr: parseDecimalPtBr
    };

    document.addEventListener("DOMContentLoaded", function () {
        destacarMenuLateralAtivo();
        inicializarCamposDecimais();
        inicializarSwitchesCondicionais();
        inicializarDataTablesDesignSystem();
    });
})();
