(function () {
    "use strict";

    function initAutoDismissAlerts() {
        document.querySelectorAll("[data-auto-dismiss]").forEach(function (el) {
            var delay = parseInt(el.getAttribute("data-auto-dismiss"), 10) || 4000;
            window.setTimeout(function () {
                if (typeof bootstrap !== "undefined" && bootstrap.Alert) {
                    bootstrap.Alert.getOrCreateInstance(el).close();
                } else {
                    el.remove();
                }
            }, delay);
        });
    }

    function initStickyHeader() {
        var header = document.getElementById("siteHeader");
        if (!header || !header.classList.contains("borala-header-vitrine")) return;

        var onScroll = function () {
            header.classList.toggle("is-scrolled", window.scrollY > 8);
        };
        window.addEventListener("scroll", onScroll, { passive: true });
        onScroll();
    }

    function initHeroSearch() {
        var input = document.getElementById("heroSearchInput");
        var clearBtn = document.getElementById("btnHeroClearSearch");
        if (!input || !clearBtn) return;

        var syncClear = function () {
            clearBtn.classList.toggle("is-visible", input.value.trim().length > 0);
        };

        input.addEventListener("input", syncClear);
        clearBtn.addEventListener("click", function () {
            input.value = "";
            syncClear();
            input.focus();
        });
        syncClear();
    }

    function updateRailShellState(shell) {
        var track = shell ? shell.querySelector(".rail-track") : null;
        if (!track) return;
        var maxScroll = Math.max(0, track.scrollWidth - track.clientWidth);
        shell.classList.toggle("can-scroll-left", track.scrollLeft > 4);
        shell.classList.toggle("can-scroll-right", maxScroll > 4 && track.scrollLeft < maxScroll - 4);
    }

    function updateAllRailShells() {
        document.querySelectorAll(".rail-shell").forEach(updateRailShellState);
    }

    function initRailArrows() {
        var container = document.getElementById("catalogo");
        if (!container) return;

        document.querySelectorAll(".rail-shell").forEach(function (shell) {
            var track = shell.querySelector(".rail-track");
            if (!track) return;
            track.addEventListener("scroll", function () {
                updateRailShellState(shell);
            }, { passive: true });
            updateRailShellState(shell);
        });

        window.addEventListener("resize", updateAllRailShells, { passive: true });

        container.addEventListener("click", function (ev) {
            var scrollBtn = ev.target.closest("[data-scroll-rail]");
            if (!scrollBtn) return;
            var rail = document.getElementById("rail-" + scrollBtn.dataset.scrollRail);
            if (!rail) return;
            var dir = Number(scrollBtn.dataset.dir) || 1;
            var step = Math.max(320, Math.round(rail.clientWidth * 0.72));
            rail.scrollBy({ left: dir * step, behavior: "smooth" });
        });
    }

    function initScrollReveal() {
        var targets = Array.from(document.querySelectorAll(".vitrine-prateleiras > section, .org-band"));
        if (targets.length === 0) return;

        var reducedMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
        if (reducedMotion || !("IntersectionObserver" in window)) {
            targets.forEach(function (el) {
                el.classList.add("is-revealed");
            });
            return;
        }

        targets.forEach(function (el) {
            var rect = el.getBoundingClientRect();
            if (rect.top < window.innerHeight * 0.92) {
                el.classList.add("borala-reveal", "is-revealed");
            } else {
                el.classList.add("borala-reveal");
            }
        });

        var observer = new IntersectionObserver(function (entries) {
            entries.forEach(function (entry) {
                if (entry.isIntersecting) {
                    entry.target.classList.add("is-revealed");
                    observer.unobserve(entry.target);
                }
            });
        }, { threshold: 0.08, rootMargin: "0px 0px -32px 0px" });

        targets.forEach(function (el) {
            if (!el.classList.contains("is-revealed")) {
                observer.observe(el);
            }
        });
    }

    function initImageFallbacks() {
        function aplicarFallback(img) {
            var cover = img.closest(".card-cover");
            if (!cover || cover.querySelector(".card-cover-fallback")) return;
            var card = img.closest(".borala-card");
            var fallback = document.createElement("div");
            fallback.className = "card-cover-svg card-cover-fallback";
            fallback.setAttribute("aria-hidden", "true");
            fallback.innerHTML =
                '<div class="fallback-logo-box"><img src="/img/LOGOTIPO.png" alt="" /></div>' +
                '<span class="fallback-caption">Boralá Eventos</span>';
            cover.innerHTML = "";
            cover.appendChild(fallback);
            if (card) card.setAttribute("data-cover-fallback", "1");
        }

        document.querySelectorAll(".card-cover-img").forEach(function (img) {
            if (img.complete && img.naturalWidth === 0) {
                aplicarFallback(img);
                return;
            }
            img.addEventListener("error", function () {
                aplicarFallback(img);
            }, { once: true });
        });
    }

    function initVitrineFilters() {
        var root = document.querySelector(".borala-vitrine");
        var catStrip = document.getElementById("categoryStrip");
        var quickBar = document.getElementById("quickFilterBar");
        var shelves = document.getElementById("vitrinePrateleiras");
        var filteredSection = document.getElementById("catalogoFiltrado");
        var filteredGrid = document.getElementById("filteredGrid");
        var filteredEmptyBox = document.getElementById("filteredEmptyBox");
        var pool = document.getElementById("catalogoPool");

        if (!root || !catStrip || !quickBar) return;

        var summaryEl = document.getElementById("catalogSummaryCount");
        var filteredTitle = document.getElementById("filteredTitle");
        var filteredSubtitle = document.getElementById("filteredSubtitle");
        var btnBuscaAvancada = document.getElementById("btnAbrirBuscaAvancada");
        var btnReset = document.getElementById("btnResetFilters");
        var btnEmptyClear = document.getElementById("btnEmptyFilterClear");

        var estadoAtivo = root.dataset.estadoAtivo || "";
        var buscarBaseUrl = root.dataset.buscarUrl || "/Home/Buscar";
        var allCards = pool ? Array.from(pool.querySelectorAll(".borala-card")) : [];

        var state = {
            selectedTypeId: 0,
            selectedTypeName: "Todos",
            quickFilter: "todos"
        };

        function getLocHeroText() {
            var heroSpan = document.querySelector("[data-loc-hero]");
            return (heroSpan && heroSpan.textContent ? heroSpan.textContent.trim() : root.dataset.locHeroText) || "todo o Brasil";
        }

        function cardMatches(card) {
            if (state.selectedTypeId > 0 && Number(card.dataset.tipoId) !== state.selectedTypeId) {
                return false;
            }
            if (state.quickFilter === "gratuitos" && card.dataset.gratuito !== "1") {
                return false;
            }
            if (state.quickFilter === "certificado" && card.dataset.certificado !== "1") {
                return false;
            }
            if (state.quickFilter === "subeventos" && card.dataset.subeventos !== "1") {
                return false;
            }
            return true;
        }

        function buildBuscarUrl() {
            var params = new URLSearchParams();
            if (estadoAtivo) params.set("Estado", estadoAtivo);
            if (state.selectedTypeId > 0) params.set("IdTipoEvento", String(state.selectedTypeId));
            if (state.quickFilter === "gratuitos") params.set("Gratuito", "true");
            if (state.quickFilter === "certificado") params.set("PossuiCertificado", "true");
            if (state.quickFilter === "subeventos") params.set("PossuiSubeventos", "true");
            var query = params.toString();
            return query ? buscarBaseUrl + "?" + query : buscarBaseUrl;
        }

        function applyFilters() {
            var locText = getLocHeroText();
            var matched = allCards.filter(cardMatches);

            if (summaryEl && allCards.length > 0) {
                summaryEl.textContent = matched.length === 1
                    ? "1 evento vigente em " + locText
                    : matched.length + " eventos vigentes em " + locText;
            }

            if (!shelves || !filteredSection || !filteredGrid) return;

            var isFiltered = state.selectedTypeId > 0 || state.quickFilter !== "todos";
            if (!isFiltered) {
                shelves.hidden = false;
                filteredSection.hidden = true;
                window.requestAnimationFrame(updateAllRailShells);
                return;
            }

            shelves.hidden = true;
            filteredSection.hidden = false;

            var parts = [];
            if (state.selectedTypeId > 0) parts.push(state.selectedTypeName);
            if (state.quickFilter === "gratuitos") parts.push("Gratuitos");
            if (state.quickFilter === "certificado") parts.push("Com certificado");
            if (state.quickFilter === "subeventos") parts.push("Com subeventos");

            if (filteredTitle) {
                filteredTitle.textContent = "Resultados: " + parts.join(" · ");
            }
            if (filteredSubtitle) {
                filteredSubtitle.textContent = (matched.length === 1 ? "1 evento encontrado" : matched.length + " eventos encontrados") + " em " + locText;
            }
            if (btnBuscaAvancada) {
                btnBuscaAvancada.setAttribute("href", buildBuscarUrl());
            }

            filteredGrid.innerHTML = "";
            if (matched.length === 0) {
                filteredGrid.hidden = true;
                if (filteredEmptyBox) filteredEmptyBox.hidden = false;
            } else {
                filteredGrid.hidden = false;
                if (filteredEmptyBox) filteredEmptyBox.hidden = true;
                matched.forEach(function (card) {
                    filteredGrid.appendChild(card.cloneNode(true));
                });
            }
        }

        function resetFilters() {
            state.selectedTypeId = 0;
            state.selectedTypeName = "Todos";
            state.quickFilter = "todos";

            catStrip.querySelectorAll("[data-type-id]").forEach(function (btn) {
                var active = Number(btn.dataset.typeId) === 0;
                btn.classList.toggle("is-active", active);
                btn.setAttribute("aria-selected", String(active));
            });

            quickBar.querySelectorAll("[data-qfilter]").forEach(function (btn) {
                var active = btn.dataset.qfilter === "todos";
                btn.classList.toggle("is-active", active);
                btn.setAttribute("aria-checked", String(active));
            });

            applyFilters();
        }

        catStrip.addEventListener("click", function (ev) {
            var btn = ev.target.closest("[data-type-id]");
            if (!btn) return;
            state.selectedTypeId = Number(btn.dataset.typeId) || 0;
            state.selectedTypeName = btn.dataset.typeName || "Todos";

            catStrip.querySelectorAll("[data-type-id]").forEach(function (item) {
                var active = item === btn;
                item.classList.toggle("is-active", active);
                item.setAttribute("aria-selected", String(active));
            });

            applyFilters();
        });

        quickBar.addEventListener("click", function (ev) {
            var btn = ev.target.closest("[data-qfilter]");
            if (!btn) return;
            state.quickFilter = btn.dataset.qfilter || "todos";

            quickBar.querySelectorAll("[data-qfilter]").forEach(function (item) {
                var active = item === btn;
                item.classList.toggle("is-active", active);
                item.setAttribute("aria-checked", String(active));
            });

            applyFilters();
        });

        if (btnReset) btnReset.addEventListener("click", resetFilters);
        if (btnEmptyClear) btnEmptyClear.addEventListener("click", resetFilters);
    }

    document.addEventListener("DOMContentLoaded", function () {
        initAutoDismissAlerts();
        initStickyHeader();
        initHeroSearch();
        initRailArrows();
        initScrollReveal();
        initImageFallbacks();
        initVitrineFilters();
    });
})();
