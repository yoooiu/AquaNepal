// AquaNepal — public site interactions
// Kept dependency-free (Bootstrap is only used for the gallery modal).
(function () {
    "use strict";

    /* Sticky navigation ------------------------------------------------ */
    var nav = document.getElementById("siteNav");
    var navToggle = document.getElementById("navToggle");
    var navLinks = document.getElementById("navLinks");

    function updateNavOnScroll() {
        if (!nav) return;
        nav.classList.toggle("is-scrolled", window.scrollY > 24);
    }

    function closeMenu() {
        if (!nav || !navToggle) return;
        nav.classList.remove("menu-open");
        navToggle.setAttribute("aria-expanded", "false");
    }

    if (navToggle) {
        navToggle.addEventListener("click", function () {
            var isOpen = nav.classList.toggle("menu-open");
            navToggle.setAttribute("aria-expanded", isOpen ? "true" : "false");
        });
    }

    if (navLinks) {
        navLinks.addEventListener("click", function (event) {
            if (event.target.closest("a")) closeMenu();
        });
    }

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape") closeMenu();
    });

    window.addEventListener("resize", function () {
        if (window.innerWidth > 992) closeMenu();
    });

    updateNavOnScroll();
    window.addEventListener("scroll", updateNavOnScroll, { passive: true });

    /* Scroll reveal ---------------------------------------------------- */
    var revealItems = Array.prototype.slice.call(document.querySelectorAll(".reveal"));

    if (revealItems.length) {
        if ("IntersectionObserver" in window) {
            var observer = new IntersectionObserver(function (entries) {
                entries.forEach(function (entry) {
                    if (entry.isIntersecting) {
                        entry.target.classList.add("is-visible");
                        observer.unobserve(entry.target);
                    }
                });
            }, { threshold: 0.12, rootMargin: "0px 0px -40px 0px" });

            revealItems.forEach(function (item) { observer.observe(item); });
        } else {
            revealItems.forEach(function (item) { item.classList.add("is-visible"); });
        }
    }

    /* Gallery lightbox ------------------------------------------------- */
    var galleryModalElement = document.getElementById("galleryModal");

    if (galleryModalElement && window.bootstrap) {
        var modal = new window.bootstrap.Modal(galleryModalElement);
        var modalImage = document.getElementById("galleryModalImage");
        var modalTitle = document.getElementById("galleryModalTitle");
        var modalText = document.getElementById("galleryModalText");

        document.querySelectorAll("[data-gallery-image]").forEach(function (item) {
            item.addEventListener("click", function () {
                modalImage.src = item.getAttribute("data-gallery-image");
                modalImage.alt = item.getAttribute("data-gallery-title") || "";
                modalTitle.textContent = item.getAttribute("data-gallery-title") || "";
                modalText.textContent = item.getAttribute("data-gallery-caption") || "";
                modal.show();
            });
        });
    }

    /* Product search ---------------------------------------------------- */
    // The server handles ?q= across the full catalogue; while typing, JS narrows
    // the rendered cards live, hides the category grid so results stay in view,
    // and shows an instant match count.
    var productSearch = document.getElementById("productSearch");
    var productSearchClear = document.getElementById("productSearchClear");
    var productSearchStatus = document.getElementById("productSearchStatus");
    var productSearchEmpty = document.querySelector("[data-product-search-empty]");
    var productCategories = document.querySelector("[data-product-categories]");
    var productSearchResets = Array.prototype.slice.call(document.querySelectorAll("[data-product-search-reset]"));
    var productItems = Array.prototype.slice.call(document.querySelectorAll("[data-product-item]"));

    if (productSearch) {
        var hadServerQuery = productSearch.getAttribute("data-server-query") === "true";
        var clearUrl = productSearch.getAttribute("data-clear-url");

        var applyProductSearch = function () {
            var rawValue = productSearch.value.trim();
            var terms = rawValue.toLowerCase().split(/\s+/).filter(Boolean);
            var matchCount = 0;

            productItems.forEach(function (item) {
                var haystack = (item.getAttribute("data-search-text") || "").toLowerCase();
                var isMatch = terms.every(function (term) {
                    return haystack.indexOf(term) !== -1;
                });

                item.classList.toggle("d-none", !isMatch);
                if (isMatch) matchCount += 1;
            });

            if (productCategories) {
                productCategories.classList.toggle("d-none", terms.length > 0);
            }

            if (productSearchClear) {
                productSearchClear.hidden = productSearch.value.length === 0;
            }

            if (productSearchStatus) {
                if (terms.length === 0) {
                    productSearchStatus.hidden = true;
                    productSearchStatus.textContent = "";
                } else {
                    productSearchStatus.hidden = false;
                    productSearchStatus.textContent = matchCount === 0
                        ? "No matching products found"
                        : matchCount === 1
                            ? "Showing 1 matching product"
                            : "Showing " + matchCount + " matching products";
                }
            }

            if (productSearchEmpty) {
                productSearchEmpty.classList.toggle("d-none", productItems.length === 0 || matchCount > 0);
            }
        };

        var clearProductSearch = function () {
            if (hadServerQuery && clearUrl) {
                window.location.href = clearUrl;
                return;
            }
            productSearch.value = "";
            applyProductSearch();
            productSearch.focus();
        };

        productSearch.addEventListener("input", applyProductSearch);
        productSearch.addEventListener("keydown", function (event) {
            if (event.key === "Escape" && productSearch.value.length > 0) {
                event.preventDefault();
                clearProductSearch();
            }
        });

        if (productSearchClear) {
            productSearchClear.addEventListener("click", clearProductSearch);
        }

        productSearchResets.forEach(function (button) {
            button.addEventListener("click", clearProductSearch);
        });

        applyProductSearch();
    }

    /* Auto-dismiss flash messages -------------------------------------- */
    document.querySelectorAll("[data-auto-dismiss]").forEach(function (alert) {
        window.setTimeout(function () {
            alert.style.transition = "opacity .4s ease";
            alert.style.opacity = "0";
            window.setTimeout(function () { alert.remove(); }, 400);
        }, 6000);
    });

    /* Current year in the footer --------------------------------------- */
    document.querySelectorAll("[data-current-year]").forEach(function (element) {
        element.textContent = new Date().getFullYear();
    });
})();
