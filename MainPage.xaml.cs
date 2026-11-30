
using System;
using System.Collections.ObjectModel;
using System.Net.Http;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace GitLabApp
{
    public sealed partial class MainPage : Page
    {
        private static readonly HttpClient Client = new HttpClient();

        private ObservableCollection<GitLabItem> Items =
            new ObservableCollection<GitLabItem>();

        private int projectId;
        private string projectName = "";
        private string branch = "main";
        private string currentPath = "";
        private string mode = "projects";

        public MainPage()
        {
            InitializeComponent();
            ItemsList.ItemsSource = Items;

            Loaded += async (s, e) =>
                await LoadProjects("");
        }

        private string Api
        {
            get { return "https://gitlab.com/api/v4"; }
        }

        private void ApplyToken()
        {
            Client.DefaultRequestHeaders.Remove("PRIVATE-TOKEN");

            string token = TokenBox.Password.Trim();

            if (!string.IsNullOrEmpty(token))
                Client.DefaultRequestHeaders.TryAddWithoutValidation(
                    "PRIVATE-TOKEN", token);
        }

        private async Task<string> GetAsync(string url)
        {
            ApplyToken();

            var response = await Client.GetAsync(url);
            string result = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new Exception(
                    "HTTP " + (int)response.StatusCode);

            return result;
        }

        private static string Str(JsonObject obj, string key)
        {
            IJsonValue value;

            if (obj.TryGetValue(key, out value) &&
                value.ValueType == JsonValueType.String)
                return value.GetString();

            return "";
        }

        private static int Num(JsonObject obj, string key)
        {
            IJsonValue value;

            if (obj.TryGetValue(key, out value) &&
                value.ValueType == JsonValueType.Number)
                return (int)value.GetNumber();

            return 0;
        }

        private async Task LoadProjects(string search)
        {
            mode = "projects";
            projectId = 0;
            currentPath = "";

            FilesButton.IsEnabled = false;
            IssuesButton.IsEnabled = false;
            FileContent.Visibility = Visibility.Collapsed;
            ItemsList.Visibility = Visibility.Visible;

            Items.Clear();
            StatusText.Text = "Загружаем проекты...";

            string url = Api +
                "/projects?visibility=public&order_by=star_count" +
                "&sort=desc&per_page=30";

            if (!string.IsNullOrWhiteSpace(search))
                url = Api + "/projects?search=" +
                    Uri.EscapeDataString(search) +
                    "&simple=true&per_page=30";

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
                        Subtitle = Str(p, "path_with_namespace") +
                            " | ★ " + Num(p, "star_count"),
                        Branch = Str(p, "default_branch")
                    });
                }

                StatusText.Text = "Проектов: " + Items.Count;
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка: " + ex.Message;
            }
        }

        private async Task LoadFiles(string path)
        {
            mode = "files";
            currentPath = path;

            Items.Clear();
            FileContent.Visibility = Visibility.Collapsed;
            ItemsList.Visibility = Visibility.Visible;

            StatusText.Text = "Загружаем файлы...";

            string url = Api + "/projects/" + projectId +
                "/repository/tree?ref=" +
                Uri.EscapeDataString(branch) +
                "&per_page=100";

            if (!string.IsNullOrEmpty(path))
                url += "&path=" + Uri.EscapeDataString(path);

            try
            {
                JsonArray array =
                    JsonArray.Parse(await GetAsync(url));

                foreach (IJsonValue value in array)
                {
                    JsonObject item = value.GetObject();

                    string type = Str(item, "type");
                    string name = Str(item, "name");
                    string itemPath = Str(item, "path");

                    Items.Add(new GitLabItem
                    {
                        Title = (type == "tree" ? "[ПАПКА] " : "[ФАЙЛ] ") + name,
                        Subtitle = itemPath,
                        Path = itemPath,
                        Type = type
                    });
                }

                StatusText.Text = projectName + " / " + path;
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка: " + ex.Message;
            }
        }

        private async Task LoadIssues()
        {
            mode = "issues";
            Items.Clear();

            StatusText.Text = "Загружаем Issues...";

            try
            {
                JsonArray array = JsonArray.Parse(
                    await GetAsync(Api + "/projects/" +
                    projectId + "/issues?per_page=50"));

                foreach (IJsonValue value in array)
                {
                    JsonObject issue = value.GetObject();

                    Items.Add(new GitLabItem
                    {
                        Title = "#" + Num(issue, "iid") +
                            " " + Str(issue, "title"),
                        Subtitle = "Статус: " +
                            Str(issue, "state")
                    });
                }

                StatusText.Text = "Issues: " + Items.Count;
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка: " + ex.Message;
            }
        }

        private async Task OpenFile(string path)
        {
            StatusText.Text = "Открываем файл...";

            try
            {
                string url = Api + "/projects/" + projectId +
                    "/repository/files/" +
                    Uri.EscapeDataString(path) +
                    "/raw?ref=" +
                    Uri.EscapeDataString(branch);

                string content = await GetAsync(url);

                ItemsList.Visibility = Visibility.Collapsed;
                FileContent.Visibility = Visibility.Visible;
                FileContent.Text = content;

                StatusText.Text = path;
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка: " + ex.Message;
            }
        }

        private async void Item_Selected(
            object sender, SelectionChangedEventArgs e)
        {
            var item = ItemsList.SelectedItem as GitLabItem;
            ItemsList.SelectedItem = null;

            if (item == null)
                return;

            if (mode == "projects")
            {
                projectId = item.Id;
                projectName = item.Title;
                branch = string.IsNullOrEmpty(item.Branch)
                    ? "main" : item.Branch;

                FilesButton.IsEnabled = true;
                IssuesButton.IsEnabled = true;

                await LoadFiles("");
            }
            else if (mode == "files")
            {
                if (item.Type == "tree")
                    await LoadFiles(item.Path);
                else
                    await OpenFile(item.Path);
            }
        }

        private async void Search_Click(
            object sender, RoutedEventArgs e)
        {
            await LoadProjects(SearchBox.Text);
        }

        private async void Projects_Click(
            object sender, RoutedEventArgs e)
        {
            await LoadProjects("");
        }

        private async void Files_Click(
            object sender, RoutedEventArgs e)
        {
            if (projectId != 0)
                await LoadFiles("");
        }

        private async void Issues_Click(
            object sender, RoutedEventArgs e)
        {
            if (projectId != 0)
                await LoadIssues();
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
