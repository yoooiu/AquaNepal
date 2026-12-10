// AquaNepal — public site interactions
// Kept dependency-free (Bootstrap is only used for the gallery modal).
(function () {
    "use strict";

    /* Sticky navigation ------------------------------------------------ */
    var nav = document.getElementById("siteNav");
    var navToggle = document.getElementById("navToggle");
    var navLinks = document.getElementById("navLinks");

    // The see-through navbar carries white text, so it only works over a dark
    // banner (the home hero or a page header). Any page that opens on a light
    // body gets the solid navbar from the start, not just after scrolling.
    var navStartsSolid = !document.querySelector(".hero, .page-header");

    function updateNavOnScroll() {
        if (!nav) return;
        nav.classList.toggle("is-scrolled", navStartsSolid || window.scrollY > 24);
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
    // the rendered cards live, hides the category grid and shelf header so
    // results stay in view, and shows an instant match count. If the page was
    // loaded with a server ?q= filter and the user widens or clears the query,
    // JS refreshes the shelf via fetch so they never get stuck on a subset.
    var productSearch = document.getElementById("productSearch");
    var productSearchForm = document.querySelector("[data-product-search-form]");
    var productSearchClear = document.getElementById("productSearchClear");
    var productSearchStatus = document.getElementById("productSearchStatus");
    var productCategories = document.querySelector("[data-product-categories]");
    var productShelf = document.querySelector("[data-product-shelf]");
    var productToolbar = document.querySelector("[data-product-toolbar]");

    // The search bar and chips stay on screen while the shelf scrolls. A line
    // and a soft shadow mark the bar once it leaves its own place.
    if (productToolbar) {
        var navBar = document.querySelector(".site-nav");
        var navHeightTimer = null;

        // The bar parks under the navigation bar. Its height changes with the
        // width and while it shrinks on scroll, so measure it once the page
        // stops moving and write the height into CSS.
        var measureNavHeight = function () {
            if (!navBar) return;

            // Above the fold the bar is tall and still growing; the default
            // offset is close enough until the visitor scrolls.
            if (!navBar.classList.contains("is-scrolled")) {
                document.documentElement.style.removeProperty("--nav-height");
                return;
            }

            document.documentElement.style.setProperty(
                "--nav-height", Math.round(navBar.getBoundingClientRect().height) + "px");
        };

        var markToolbarWhenStuck = function () {
            var top = productToolbar.getBoundingClientRect().top;
            var limit = navBar ? navBar.getBoundingClientRect().height + 1 : 73;
            productToolbar.classList.toggle("is-stuck", top <= limit);
        };

        var queueNavMeasure = function () {
            window.clearTimeout(navHeightTimer);
            navHeightTimer = window.setTimeout(measureNavHeight, 380);
        };

        measureNavHeight();
        markToolbarWhenStuck();
        window.addEventListener("scroll", function () {
            markToolbarWhenStuck();
            queueNavMeasure();
        }, { passive: true });
        window.addEventListener("resize", function () {
            measureNavHeight();
            markToolbarWhenStuck();
        });
    }

    if (productSearch) {
        var hadServerQuery = productSearch.getAttribute("data-server-query") === "true";
        var lastServerQuery = productSearch.value.trim().toLowerCase();
        var clearUrl = productSearch.getAttribute("data-clear-url");
        var refreshTimer = null;
        var activeRequest = null;

        var getShelfElements = function () {
            return {
                shelfHead: document.querySelector("[data-shelf-head]"),
                emptyMsg: document.querySelector("[data-product-search-empty]"),
                resets: Array.prototype.slice.call(document.querySelectorAll("[data-product-search-reset]")),
                items: Array.prototype.slice.call(document.querySelectorAll("[data-product-item]"))
            };
        };

        var bindResetButtons = function (resets) {
            resets.forEach(function (button) {
                if (button.getAttribute("data-reset-bound") === "true") return;
                button.setAttribute("data-reset-bound", "true");
                button.addEventListener("click", clearProductSearch);
            });
        };

        var applyProductSearch = function () {
            var rawValue = productSearch.value.trim();
            var terms = rawValue.toLowerCase().split(/\s+/).filter(Boolean);
            var shelf = getShelfElements();
            var matchCount = 0;

            bindResetButtons(shelf.resets);

            shelf.items.forEach(function (item) {
                var haystack = (item.getAttribute("data-search-text") || "").toLowerCase();
                var isMatch = terms.every(function (term) {
                    return haystack.indexOf(term) !== -1;
                });

                item.classList.toggle("d-none", !isMatch);
                if (isMatch) matchCount += 1;
            });

            var isSearching = terms.length > 0;

            if (productCategories) {
                productCategories.classList.toggle("d-none", isSearching);
            }

            if (shelf.shelfHead) {
                shelf.shelfHead.classList.toggle("d-none", isSearching);
            }


            if (productSearchClear) {
                productSearchClear.hidden = rawValue.length === 0;
            }

            if (productSearchStatus) {
                if (!isSearching || shelf.items.length === 0 || matchCount === 0) {
                    productSearchStatus.hidden = true;
                    productSearchStatus.textContent = "";
                } else {
                    productSearchStatus.hidden = false;
                    productSearchStatus.textContent = matchCount === 1
                        ? "Showing 1 matching product"
                        : "Showing " + matchCount + " matching products";
                }
            }

            if (shelf.emptyMsg) {
                shelf.emptyMsg.classList.toggle("d-none", shelf.items.length === 0 || matchCount > 0);
            }

            return { rawValue: rawValue, terms: terms, matchCount: matchCount };
        };

        var buildSearchUrl = function (queryValue) {
            var baseAction = ((productSearchForm && productSearchForm.getAttribute("action")) ||
                (window.location && window.location.pathname) ||
                "/products").split("#")[0];
            var params = new URLSearchParams();
            var categoryInput = productSearchForm && productSearchForm.querySelector('input[name="category"]');

            if (categoryInput && categoryInput.value) {
                params.set("category", categoryInput.value);
            }

            if (queryValue) {
                params.set("q", queryValue);
            }

            var qs = params.toString();
            return qs ? baseAction + "?" + qs : baseAction;
        };

        var refreshShelfFromServer = function (queryValue) {
            if (typeof window.fetch !== "function" || typeof window.DOMParser !== "function" || !productShelf) {
                return false;
            }

            if (activeRequest) {
                activeRequest.abort();
            }

            activeRequest = typeof window.AbortController === "function" ? new window.AbortController() : null;
            var url = buildSearchUrl(queryValue);

            window.fetch(url, activeRequest ? { signal: activeRequest.signal } : undefined)
                .then(function (response) {
                    if (!response.ok) throw new Error("Search request failed");
                    return response.text();
                })
                .then(function (html) {
                    var doc = new window.DOMParser().parseFromString(html, "text/html");
                    var nextShelf = doc.querySelector("[data-product-shelf]");
                    if (!nextShelf) return;

                    productShelf.innerHTML = nextShelf.innerHTML;
                    hadServerQuery = queryValue.length > 0;
                    lastServerQuery = queryValue.toLowerCase();
                    productSearch.setAttribute("data-server-query", hadServerQuery ? "true" : "false");

                    if (window.history && typeof window.history.replaceState === "function") {
                        window.history.replaceState(null, "", url + "#productExplore");
                    }

                    applyProductSearch();
                })
                .catch(function () {
                    // Ignore aborted requests or transient network failures.
                });

            return true;
        };

        var scheduleServerRefreshIfNeeded = function (state) {
            if (!hadServerQuery) return;

            var currentLower = state.rawValue.toLowerCase();
            var isNarrowingServerQuery = lastServerQuery.length > 0 &&
                currentLower.indexOf(lastServerQuery) !== -1 &&
                state.matchCount > 0;

            if (isNarrowingServerQuery) {
                if (refreshTimer) window.clearTimeout(refreshTimer);
                return;
            }

            if (refreshTimer) window.clearTimeout(refreshTimer);
            refreshTimer = window.setTimeout(function () {
                refreshShelfFromServer(state.rawValue);
            }, state.rawValue.length === 0 ? 120 : 220);
        };

        var clearProductSearch = function () {
            if (refreshTimer) window.clearTimeout(refreshTimer);

            if (hadServerQuery) {
                productSearch.value = "";
                if (!refreshShelfFromServer("") && clearUrl) {
                    window.location.href = clearUrl;
                    return;
                }
                productSearch.focus();
                return;
            }

            productSearch.value = "";
            applyProductSearch();
            productSearch.focus();
        };

        productSearch.addEventListener("input", function () {
            var state = applyProductSearch();
            scheduleServerRefreshIfNeeded(state);
        });

        productSearch.addEventListener("keydown", function (event) {
            if (event.key === "Escape" && productSearch.value.length > 0) {
                event.preventDefault();
                clearProductSearch();
            }
        });

        if (productSearchClear) {
            productSearchClear.addEventListener("click", clearProductSearch);
        }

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
