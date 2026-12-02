// AquaNepal — admin shell behaviour
(function () {
    "use strict";

    var shell = document.getElementById("adminShell");
    var toggle = document.getElementById("sidebarToggle");
    var backdrop = document.getElementById("adminBackdrop");
    var storageKey = "aquanepal.sidebar.collapsed";

    function isMobile() {
        return window.innerWidth <= 991;
    }

    function setCollapsed(collapsed) {
        if (!shell) return;
        shell.classList.toggle("is-collapsed", collapsed);
        if (toggle) toggle.setAttribute("aria-expanded", collapsed ? "false" : "true");
        if (!isMobile()) {
            window.localStorage.setItem(storageKey, collapsed ? "1" : "0");
        }
    }

    if (shell && toggle) {
        if (!isMobile() && window.localStorage.getItem(storageKey) === "1") {
            setCollapsed(true);
        }

        toggle.addEventListener("click", function () {
            if (isMobile()) {
                shell.classList.toggle("is-mobile-open");
            } else {
                setCollapsed(!shell.classList.contains("is-collapsed"));
            }
        });
    }

    if (backdrop) {
        backdrop.addEventListener("click", function () {
            if (shell) shell.classList.remove("is-mobile-open");
        });
    }

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape" && shell) {
            shell.classList.remove("is-mobile-open");
        }
    });

    window.addEventListener("resize", function () {
        if (shell && !isMobile()) {
            shell.classList.remove("is-mobile-open");
        }
    });

    /* Client-side table filter --------------------------------------------- */
    var search = document.getElementById("staffSearch");
    var table = document.getElementById("staffTable");
    var noResults = document.getElementById("staffNoResults");

    if (search && table) {
        search.addEventListener("input", function () {
            var term = search.value.trim().toLowerCase();
            var rows = table.querySelectorAll("tbody tr");
            var visible = 0;

            rows.forEach(function (row) {
                var haystack = row.getAttribute("data-search") || row.textContent.toLowerCase();
                var matches = term === "" || haystack.indexOf(term) !== -1;
                row.hidden = !matches;
                if (matches) visible++;
            });

            if (noResults) noResults.hidden = visible !== 0;
        });
    }
})();
