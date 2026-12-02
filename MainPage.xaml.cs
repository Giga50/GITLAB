
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.IO;

using Windows.Data.Json;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.System;

namespace GitLabApp
{
    public sealed partial class MainPage : Page
    {
        private static readonly HttpClient Client =
            new HttpClient();

        private ObservableCollection<GitLabItem> Items =
            new ObservableCollection<GitLabItem>();

        private int projectId;
        private string projectName = "";
        private string branch = "main";
        private string currentPath = "";
        private string currentFilePath = "";
        private string currentSearch = "";
        private string mode = "projects";
        private int projectPage = 1;

        private string Api
        {
            get { return "https://gitlab.com/api/v4"; }
        }

        public MainPage()
        {
            InitializeComponent();

            ItemsList.ItemsSource = Items;

            ThemeBox.SelectedIndex = 0;

            Loaded += async (s, e) =>
            {
                await LoadProjects("", false);
            };
        }

        private async Task<string> GetAsync(string url)
        {
            var response = await Client.GetAsync(url);

            string result =
                await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(
                    "HTTP " + (int)response.StatusCode);
            }

            return result;
        }

        private static string Str(JsonObject obj, string key)
        {
            IJsonValue value;

            if (obj.TryGetValue(key, out value) &&
                value.ValueType == JsonValueType.String)
            {
                return value.GetString();
            }

            return "";
        }

        private static int Num(JsonObject obj, string key)
        {
            IJsonValue value;

            if (obj.TryGetValue(key, out value) &&
                value.ValueType == JsonValueType.Number)
            {
                return (int)value.GetNumber();
            }

            return 0;
        }

        private async Task LoadProjects(
            string search, bool append)
        {
            mode = "projects";

            if (!append)
            {
                currentSearch = search;
                projectPage = 1;
                Items.Clear();

                FilePanel.Visibility = Visibility.Collapsed;
                ItemsList.Visibility = Visibility.Visible;

                BackButton.IsEnabled = false;
                IssuesButton.IsEnabled = false;
            }

            StatusText.Text = "Ищем проекты...";

            string url = Api +
                "/projects?visibility=public" +
                "&order_by=star_count" +
                "&sort=desc" +
                "&simple=true" +
                "&per_page=50" +
                "&page=" + projectPage;

            if (!string.IsNullOrWhiteSpace(currentSearch))
            {
                url += "&search=" +
                    Uri.EscapeDataString(currentSearch);
            }

            try
            {
                JsonArray array =
                    JsonArray.Parse(await GetAsync(url));

                foreach (IJsonValue value in array)
                {
                    JsonObject p = value.GetObject();

                    Items.Add(new GitLabItem
                    {
                        Id = Num(p, "id"),
                        Title = Str(p, "name"),

                        Subtitle =
                            Str(p, "path_with_namespace") +
                            " | ★ " +
                            Num(p, "star_count"),

                        Branch = Str(p, "default_branch"),
                        Type = "project"
                    });
                }

                LoadMoreButton.Visibility =
                    array.Count >= 50
                    ? Visibility.Visible
                    : Visibility.Collapsed;

                StatusText.Text =
                    "Найдено проектов: " + Items.Count;
            }
            catch (Exception ex)
            {
                StatusText.Text =
                    "Ошибка поиска: " + ex.Message;
            }
        }

        private async Task LoadFiles(string path)
        {
            mode = "files";
            currentPath = path;

            Items.Clear();

            FilePanel.Visibility = Visibility.Collapsed;
            ItemsList.Visibility = Visibility.Visible;

            BackButton.IsEnabled = true;

            StatusText.Text = "Загружаем файлы...";

            string url = Api +
                "/projects/" + projectId +
                "/repository/tree?ref=" +
                Uri.EscapeDataString(branch) +
                "&per_page=100";

            if (!string.IsNullOrEmpty(path))
            {
                url += "&path=" +
                    Uri.EscapeDataString(path);
            }

            try
            {
                JsonArray array =
                    JsonArray.Parse(await GetAsync(url));

                foreach (IJsonValue value in array)
                {
                    JsonObject item = value.GetObject();

                    string type = Str(item, "type");

                    Items.Add(new GitLabItem
                    {
                        Title =
                            (type == "tree" ? "📁 " : "📄 ") +
                            Str(item, "name"),

                        Subtitle = Str(item, "path"),
                        Path = Str(item, "path"),
                        Type = type
                    });
                }

                StatusText.Text =
                    projectName + " / " + path;
            }
            catch (Exception ex)
            {
                StatusText.Text =
                    "Ошибка файлов: " + ex.Message;
            }
        }

        private async Task LoadIssues()
        {
            mode = "issues";

            Items.Clear();

            FilePanel.Visibility = Visibility.Collapsed;
            ItemsList.Visibility = Visibility.Visible;

            StatusText.Text = "Загружаем Issues...";

            try
            {
                JsonArray array = JsonArray.Parse(
                    await GetAsync(
                        Api + "/projects/" +
                        projectId +
                        "/issues?per_page=50"));

                foreach (IJsonValue value in array)
                {
                    JsonObject issue = value.GetObject();

                    Items.Add(new GitLabItem
                    {
                        Title =
                            "#" + Num(issue, "iid") +
                            " " + Str(issue, "title"),

                        Subtitle =
                            "Статус: " +
                            Str(issue, "state"),

                        Type = "issue"
                    });
                }

                StatusText.Text =
                    "Issues: " + Items.Count;
            }
            catch (Exception ex)
            {
                StatusText.Text =
                    "Ошибка: " + ex.Message;
            }
        }

        private async Task OpenFile(string path)
        {
            StatusText.Text = "Открываем файл...";

            try
            {
                string url = Api +
                    "/projects/" + projectId +
                    "/repository/files/" +
                    Uri.EscapeDataString(path) +
                    "/raw?ref=" +
                    Uri.EscapeDataString(branch);

                string content = await GetAsync(url);

                currentFilePath = path;

                ItemsList.Visibility = Visibility.Collapsed;
                LoadMoreButton.Visibility = Visibility.Collapsed;

                FilePanel.Visibility = Visibility.Visible;

                FileNameText.Text = path;
                FileContentBox.Text = content;

                StatusText.Text = "Файл открыт";
            }
            catch (Exception ex)
            {
                StatusText.Text =
                    "Ошибка открытия: " + ex.Message;
            }
        }

        private async void Item_Selected(
            object sender,
            SelectionChangedEventArgs e)
        {
            GitLabItem item =
                ItemsList.SelectedItem as GitLabItem;

            ItemsList.SelectedItem = null;

            if (item == null)
                return;

            if (mode == "projects")
            {
                projectId = item.Id;
                projectName = item.Title;

                branch = string.IsNullOrEmpty(item.Branch)
                    ? "main"
                    : item.Branch;

                IssuesButton.IsEnabled = true;

                await LoadFiles("");
            }
            else if (mode == "files")
            {
                if (item.Type == "tree")
                {
                    await LoadFiles(item.Path);
                }
                else
                {
                    await OpenFile(item.Path);
                }
            }
        }

        private async void Search_Click(
            object sender,
            RoutedEventArgs e)
        {
            await LoadProjects(SearchBox.Text, false);
        }

        private async void SearchBox_KeyDown(
            object sender,
            KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                await LoadProjects(SearchBox.Text, false);
            }
        }

        private async void Projects_Click(
            object sender,
            RoutedEventArgs e)
        {
            await LoadProjects("", false);
        }

        private async void LoadMore_Click(
            object sender,
            RoutedEventArgs e)
        {
            projectPage++;

            await LoadProjects(currentSearch, true);
        }

        private async void Back_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (FilePanel.Visibility == Visibility.Visible)
            {
                await LoadFiles(currentPath);
                return;
            }

            if (mode == "files")
            {
                if (!string.IsNullOrEmpty(currentPath))
                {
                    int index = currentPath.LastIndexOf('/');

                    string parent = index >= 0
                        ? currentPath.Substring(0, index)
                        : "";

                    await LoadFiles(parent);
                }
                else
                {
                    await LoadProjects("", false);
                }
            }
        }

        private async void Issues_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (projectId != 0)
            {
                await LoadIssues();
            }
        }

        private void Copy_Click(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                DataPackage package = new DataPackage();

                package.SetText(FileContentBox.Text);

                Clipboard.SetContent(package);

                StatusText.Text = "Код скопирован";
            }
            catch (Exception ex)
            {
                StatusText.Text =
                    "Ошибка копирования: " + ex.Message;
            }
        }

        private async void Download_Click(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                FileSavePicker picker =
                    new FileSavePicker();

                string extension =
                    Path.GetExtension(currentFilePath);

                if (string.IsNullOrEmpty(extension))
                {
                    extension = ".txt";
                }

                picker.SuggestedStartLocation =
                    PickerLocationId.Downloads;

                picker.SuggestedFileName =
                    Path.GetFileName(currentFilePath);

                picker.FileTypeChoices.Add(
                    "Файл",
                    new List<string> { extension });

                StorageFile file =
                    await picker.PickSaveFileAsync();

                if (file == null)
                    return;

                await FileIO.WriteTextAsync(
                    file,
                    FileContentBox.Text);

                StatusText.Text = "Файл сохранён";
            }
            catch (Exception ex)
            {
                StatusText.Text =
                    "Ошибка скачивания: " + ex.Message;
            }
        }

        private void Theme_Changed(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (ThemeBox == null)
                return;

            if (ThemeBox.SelectedIndex == 1)
            {
                RequestedTheme = ElementTheme.Dark;
            }
            else if (ThemeBox.SelectedIndex == 2)
            {
                RequestedTheme = ElementTheme.Light;
            }
            else
            {
                RequestedTheme = ElementTheme.Default;
            }
        }
    }

    public class GitLabItem
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Path { get; set; }
        public string Type { get; set; }
        public string Branch { get; set; }
    }
}
