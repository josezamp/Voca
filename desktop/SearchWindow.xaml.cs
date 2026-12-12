using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Voca;

internal partial class SearchWindow : Window
{
    private readonly PlaybackFrame track;
    private readonly LyricsSearch search;
    private readonly long? savedId;
    public event Action<LrclibTrack>? Chosen;

    public SearchWindow(PlaybackFrame track, LyricsSearch search, long? savedId)
    {
        InitializeComponent();
        this.track = track;
        this.search = search;
        this.savedId = savedId;
        Target.Text = $"{track.Title}  ·  {LrclibTrack.FormatDuration(track.DurationSeconds)}";
        SongTitle.Text = track.Title == track.Id ? "" : track.Title;
        Artist.Text = track.Artist;
        search.Changed += Display;
        Closed += (_, _) => search.Changed -= Display;
        Display();
    }

    private void Display()
    {
        SearchStatus.Text = search.Message;
        // La versión guardada para este tema queda marcada «En uso» y seleccionada.
        var results = Array.ConvertAll(search.Results, r => r.Id == savedId ? r with { InUse = true } : r);
        Versions.ItemsSource = results;
        Versions.SelectedItem = results.FirstOrDefault(r => r.InUse);
        UseButton.IsEnabled = Versions.SelectedItem is LrclibTrack;
    }

    private async void SearchClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SongTitle.Text)) { SongTitle.Focus(); return; }
        await search.RunAsync(SongTitle.Text, Artist.Text, track.DurationSeconds);
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UseButton.IsEnabled = Versions.SelectedItem is LrclibTrack;

    private void ChooseClick(object sender, RoutedEventArgs e)
    {
        if (Versions.SelectedItem is LrclibTrack selection) Chosen?.Invoke(selection);
    }

    private void ChooseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject item && ItemsControl.ContainerFromElement(Versions, item) is ListBoxItem)
            ChooseClick(sender, e);
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
