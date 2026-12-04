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

    /* Product cards are full-card links; make sure a click anywhere on the
       card (including while it is mid-hover/transition) navigates to that
       product's detail page instead of being lost to a transform/overlay. */
    document.addEventListener("click", function (event) {
        var card = event.target.closest && event.target.closest(".product-card-link");
        if (!card) return;
        // Don't hijack clicks on interactive controls nested in the card.
        if (event.target.closest("button, input, select, textarea, a:not(.product-card-link)")) return;
        var href = card.getAttribute("href");
        if (!href) return;
        // Let modifier clicks (new tab/window) use the browser default.
        if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || event.button !== 0) return;
        event.preventDefault();
        window.location.assign(href);
    });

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
