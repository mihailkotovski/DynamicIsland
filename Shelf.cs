using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DynamicIsland;

sealed class Shelf
{
    const int ThumbnailSize = 112, IconSize = 96;
    const int BytesPerPixel = 4;

    public sealed class Item(string path)
    {
        public string Path { get; } = path;
        public string Name { get; } = System.IO.Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } name ? name : path;
        public ImageSource? Picture { get; internal set; }
        public bool IsPhoto { get; internal set; }
    }

    readonly Dispatcher _ui;
    readonly List<Item> _items = [];

    public Shelf(Dispatcher ui)
    {
        _ui = ui;
        AddNew(Settings.Shelf.Where(Exists));
    }

    public IReadOnlyList<Item> Items => _items;

    public event Action? Changed;

    public event Action<Item>? PictureLoaded;

    public bool Add(IEnumerable<string> paths)
    {
        if (!AddNew(paths.Where(Exists))) return false;
        Save();
        return true;
    }

    public void Remove(Item item)
    {
        if (_items.Remove(item)) Save();
    }

    public void Clear()
    {
        if (_items.Count == 0) return;
        _items.Clear();
        Save();
    }

    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    bool AddNew(IEnumerable<string> paths)
    {
        var added = new List<Item>();
        foreach (string path in paths)
        {
            if (_items.Any(item => string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
            var fresh = new Item(path);
            _items.Add(fresh);
            added.Add(fresh);
        }
        if (added.Count == 0) return false;

        LoadPictures(added);
        return true;
    }

    void Save()
    {
        Settings.Shelf = _items.Select(item => item.Path).ToArray();
        Changed?.Invoke();
    }

    void LoadPictures(List<Item> items)
    {
        ShellImages.RunInBackground(() =>
        {
            foreach (Item item in items)
            {
                BitmapSource? picture = ShellImages.Thumbnail(item.Path, ThumbnailSize);
                bool photo = picture != null && IsOpaque(picture);
                if (!photo) picture = ShellImages.Icon(item.Path, IconSize);
                if (picture == null) continue;
                _ui.InvokeAsync(() =>
                {
                    item.Picture = picture;
                    item.IsPhoto = photo;
                    PictureLoaded?.Invoke(item);
                });
            }
        });
    }

    static bool IsOpaque(BitmapSource picture)
    {
        int w = picture.PixelWidth, h = picture.PixelHeight;
        var pixel = new byte[BytesPerPixel];
        foreach (var (x, y) in new[] { (0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1) })
        {
            picture.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, BytesPerPixel, 0);
            if (pixel[3] < 0xFF) return false;
        }
        return true;
    }
}
