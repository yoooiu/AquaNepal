using AquaNepal.Web.Models.ViewModels;

namespace AquaNepal.Web.Services;

/// <summary>
/// Phase 1 source of public website content.
///
/// The lists below are marketing copy, not business data. Phase 4 replaces the
/// service list with the Services table and Phase 7 replaces the product
/// categories with the live catalogue. Because controllers only depend on
/// <see cref="IPublicContentService"/>, those changes stay inside this class.
/// </summary>
public class PublicContentService : IPublicContentService
{
    private static readonly IReadOnlyList<ServiceItemViewModel> AllServices = new List<ServiceItemViewModel>
    {
        new("Aquarium Installation", "aquarium-installation",
            "Complete design and installation of freshwater, planted or reef aquariums, including stand, filtration, lighting and the first cycle.",
            "bi-tools", "From NPR 18,000"),

        new("Aquarium Cleaning", "aquarium-cleaning",
            "Deep cleaning of glass, substrate, decorations and filters, with a partial water change and water quality check.",
            "bi-stars", "From NPR 2,500"),

        new("Aquarium Maintenance", "aquarium-maintenance",
            "Scheduled weekly, fortnightly or monthly visits that keep your tank stable, clear and healthy all year round.",
            "bi-calendar2-week", "From NPR 3,500 / visit"),

        new("Aquarium Repair", "aquarium-repair",
            "Leak repair, resealing, filter and pump servicing, lighting fixes and replacement of worn equipment.",
            "bi-wrench-adjustable", "Quoted after inspection"),

        new("Aquarium Consultation", "aquarium-consultation",
            "One-to-one advice on tank size, placement, equipment, budgeting and livestock for homes, offices and restaurants.",
            "bi-chat-square-text", "From NPR 1,500"),

        new("Fish Health Consultation", "fish-health-consultation",
            "Diagnosis and treatment plans for disease, parasites, algae outbreaks and sudden livestock losses.",
            "bi-heart-pulse", "From NPR 2,000"),

        new("Aquascaping", "aquascaping",
            "Nature-style layouts with driftwood, stone and live plants, arranged by aquascapers who build them for a living.",
            "bi-tree", "From NPR 12,000"),

        new("Custom Aquarium Projects", "custom-aquarium-projects",
            "Built-in and large-format aquariums for lobbies, cafés and corporate spaces, delivered as a turnkey project.",
            "bi-droplet-half", "Quoted per project")
    };

    private static readonly IReadOnlyList<ProductCategoryViewModel> AllCategories = new List<ProductCategoryViewModel>
    {
        new("Aquariums & Tanks", "Ready-made and custom glass tanks in every size, with stands and lids.",
            "bi-box-seam", "Nano to 6 ft custom builds", "/images/products/aquariums-tanks.jpg"),
        new("Fish & Livestock", "Quarantined freshwater and marine fish, invertebrates and clean-up crews.",
            "bi-water", "Freshwater, marine, inverts", "/images/products/fish-livestock.jpg"),
        new("Aquatic Plants", "Easy carpeting plants, stem plants, mosses and ferns for planted tanks.",
            "bi-flower1", "Tissue-culture and potted", "/images/products/aquatic-plants.jpg"),
        new("Fish Food", "Flakes, pellets, wafers and frozen food for every feeding habit.",
            "bi-basket", "Daily and specialty feeds", "/images/products/fish-food.jpg"),
        new("Filters & Media", "Canister filters, sponge filters, internal filters and filter media.",
            "bi-filter", "Sponges, ceramic, bio-balls", "/images/products/filters-media.jpg"),
        new("Pumps & Aeration", "Return pumps, wave makers, air pumps and complete aeration kits.",
            "bi-fan", "Submersible and external", "/images/products/pumps-aeration.jpg"),
        new("Lighting", "LED aquarium lights with programmable schedules for plants and corals.",
            "bi-lightbulb", "Planted and reef spectrum", "/images/products/lighting.jpg"),
        new("Heaters & Chillers", "Reliable thermostats and chillers for stable tropical temperatures.",
            "bi-thermometer-half", "50W to 500W", "/images/products/heaters-chillers.jpg"),
        new("Decorations", "Driftwood, rocks, caves, backgrounds and themed ornaments.",
            "bi-gem", "Natural and themed", "/images/products/decorations.jpg"),
        new("Water Care", "Conditioners, buffers, test kits, salt mix and beneficial bacteria.",
            "bi-droplet", "Test kits and dosing", "/images/products/water-care.jpg"),
        new("Accessories", "Nets, siphons, algae magnets, thermometers and everyday tools.",
            "bi-tools", "Everyday essentials", "/images/products/accessories.jpg")
    };

    /// <summary>
    /// A rotating sample of what the showroom has on the shelves. Prices are
    /// indicative, so the strip asks visitors to call about stock.
    /// </summary>
    private static readonly IReadOnlyList<FeaturedProductViewModel> FeaturedProducts =
        new List<FeaturedProductViewModel>
        {
            new("Nano planted tank set", "30 L rimless tank, filter and LED light",
                "From NPR 12,500", "/images/products/aquariums-tanks.jpg"),
            new("Canister filter, 1,200 L/h", "With ceramic media and spray bar",
                "From NPR 9,800", "/images/products/filters-media.jpg"),
            new("Programmable LED, 90 cm", "Planted spectrum with app timer",
                "From NPR 7,500", "/images/products/lighting.jpg"),
            new("Plant starter pack", "Six pots — easy carpet, stems and moss",
                "From NPR 2,200", "/images/products/aquatic-plants.jpg")
        };

    private static readonly IReadOnlyList<GalleryItemViewModel> GalleryItems = new List<GalleryItemViewModel>
    {
        new("Planted community tank", "120 cm nature aquarium with carpeting plants and neon tetras.",
            "/images/gallery-planted.jpg"),
        new("Reef display", "Mixed reef tank with soft and LPS corals, maintained monthly.",
            "/images/gallery-reef.jpg"),
        new("Living-room installation", "Built-in aquascape with concealed filtration and automated lighting.",
            "/images/hero-aquarium.jpg"),
        new("Maintenance visit", "Routine glass cleaning, filter service and water parameter testing.",
            "/images/service-maintenance.jpg"),
        new("AquaNepal showroom", "Our Jhamsikhel showroom with running display tanks and livestock.",
            "/images/showroom.jpg"),
        new("Equipment & supplies", "Filters, conditioners, food and tools stocked for same-day pickup.",
            "/images/products-supplies.jpg")
    };

    private static readonly IReadOnlyList<FaqItemViewModel> Faqs = new List<FaqItemViewModel>
    {
        new("Do you install aquariums outside Kathmandu?",
            "We install and maintain aquariums across Kathmandu, Lalitpur and Bhaktapur. Projects outside the valley are taken case by case, with transport and travel quoted separately."),

        new("How long does a new aquarium take to set up?",
            "A standard freshwater tank is installed within three to four days of the site visit. A planted or reef tank needs two to four weeks of cycling before livestock is added, and we schedule those visits for you."),

        new("What does a maintenance visit include?",
            "Every visit covers glass cleaning, substrate siphoning, a partial water change, filter rinsing, equipment inspection and water parameter testing. We record each visit in your aquarium's history."),

        new("Can you look after an aquarium I already own?",
            "Yes. We start with an inspection of the tank, filtration and livestock, then recommend either a maintenance plan or the repairs needed before one starts."),

        new("Do you sell fish and plants separately?",
            "Yes. Livestock, plants, food, equipment and water-care products are available at our Lalitpur showroom, and can be added to your maintenance invoice."),

        new("How do I book an appointment?",
            "Call us on +977 9812 345 678, message us on WhatsApp, or send a request through the Book an Appointment page. Online booking with instant slot confirmation is being rolled out; until then our team confirms every request by phone."),

        new("What payment methods do you accept?",
            "Cash, bank transfer and digital wallets such as eSewa and Khalti. Invoices are issued in Nepalese Rupees (NPR)."),

        new("What happens if my fish get sick?",
            "Book a fish health consultation. We test the water, inspect the livestock and give you a written treatment plan with the medication and dosing schedule.")
    };

    public HomeViewModel GetHomePage(IReadOnlyCollection<string>? activeServiceSlugs = null) => new()
    {
        // Cleaning and fish health stay in the catalogue (and on the Services page)
        // but are kept off the home page's shortlist, and a paused service leaves
        // the shortlist the same way it leaves the Services page.
        FeaturedServices = AllServices
            .Where(service => activeServiceSlugs is null
                || activeServiceSlugs.Contains(service.Slug, StringComparer.OrdinalIgnoreCase))
            .Where(service => service.Slug is not ("aquarium-cleaning" or "fish-health-consultation"))
            .Take(6)
            .ToList(),
        FeaturedCategories = AllCategories.Take(3).ToList(),
        Testimonials = new List<TestimonialViewModel>
        {
            new("They installed a 4 ft planted tank in our restaurant lobby and have kept it spotless for two years. Guests ask about it every day.",
                "Sujata Shrestha", "Restaurant owner, Jhamsikhel", 5),
            new("I had lost three batches of fish before AquaNepal tested my water and fixed the filtration. Not a single loss since.",
                "Bikash Tamang", "Home aquarist, Baneshwor", 5),
            new("Clear pricing, punctual technicians and a proper written report after every visit. Exactly what an office needs.",
                "Anisha Gurung", "Facilities manager, Sanepa", 5)
        },
        Stats = new List<StatViewModel>
        {
            new("500+", "Aquariums under care"),
            new("8 yrs", "Serving the Kathmandu Valley"),
            new("12", "Installations every month"),
            new("4.9/5", "Average customer rating")
        },
        TrustPoints = new List<string>
        {
            "500+ tanks under care",
            "Same-week service in the Valley",
            "Healthy, quarantined livestock"
        }
    };

    public IReadOnlyList<ServiceItemViewModel> GetServices() => AllServices;

    public IReadOnlyList<FeaturedProductViewModel> GetFeaturedProducts() => FeaturedProducts;

    public IReadOnlyList<ProductCategoryViewModel> GetProductCategories() => AllCategories;

    public IReadOnlyList<GalleryItemViewModel> GetGallery() => GalleryItems;

    public IReadOnlyList<FaqItemViewModel> GetFaqs() => Faqs;
}
