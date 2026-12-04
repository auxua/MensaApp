using MensaApp.PageModels;

namespace MensaApp.Pages
{
    public partial class MainPage : ContentPage
    {
        private int _displayedPriceGroup = -1;
        public MainPage(MainPageModel model)
        {
            InitializeComponent();
            BindingContext = model;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            // DishPriceConverter reads the app setting, not a Dish property. Recreate only
            // visible cards when that setting changed while Settings was open.
            if (_displayedPriceGroup >= 0 && _displayedPriceGroup != App.PriceGroup &&
                BindingContext is MainPageModel model)
            {
                DishCollectionView.ItemsSource = null;
                DishCollectionView.ItemsSource = model.CurrentDishes;
            }
            _displayedPriceGroup = App.PriceGroup;
        }
    }
}