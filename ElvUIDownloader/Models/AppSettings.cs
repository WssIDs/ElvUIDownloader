using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ElvUIDownloader.Utils;

namespace ElvUIDownloader.Models;

/// <summary>
/// 
/// </summary>
public partial class AppSettings(RegistryService registryService) : ObservableObject
{
    //UpdateAppInfo = new UpdateInfoModel
    //{
    //    Interval = 180
    //};
    //UpdateAddonInfo = new UpdateInfoModel
    //{
    //    Interval = 45
    //};

    public bool StartMinimize { get; set; }

    public EApplicationTheme Theme { get; set; } = EApplicationTheme.System;

    /// <summary>
    /// 
    /// </summary>
    public bool UseSystemAccentColor { get; set; } = true;

    /// <summary>
    /// 
    /// </summary>
    public string? AccentColor { get; set; }

    /// <summary>
    /// 
    /// </summary>
    public string CurrentProfile { get; set; } = "Default";

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial UpdateInfoModel UpdateAppInfo { get; set; } = new();
    
    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial UpdateInfoModel UpdateAddonInfo { get; set; } = new();

    /// <summary>
    /// 
    /// </summary>
    [JsonIgnore]
    public ObservableCollection<GroupModel> Profiles { get; set; } = [];

    public async Task LoadProfilesAsync()
    {
        var name = Assembly.GetExecutingAssembly().GetName().Name;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name!);


        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var dirInfo = new DirectoryInfo(dir);

        var profileFiles = dirInfo.GetFiles().Where(f => Path.GetExtension(f.Name) == ".prof").ToList();

        foreach (var profileFile in profileFiles.Where(profileFile => File.Exists(profileFile.FullName)))
        {
            var data = await File.ReadAllTextAsync(profileFile.FullName);

            var options = new JsonSerializerOptions
            {
                Converters = { new JsonStringEnumConverter() }
            };

            using var document = JsonDocument.Parse(data);
            if (document.RootElement.TryGetProperty(nameof(GroupModel.SubProfiles), out _))
            {
                var profileGroup = JsonSerializer.Deserialize<GroupModel>(data, options);
                
                if (profileGroup == null) continue;
                
                Profiles.Add(profileGroup);
            }
            else
            {
                // Migrate a legacy single-profile file to a group with one child profile.
                var legacyProfile = JsonSerializer.Deserialize<ProfileModel>(data, options);
                
                if (legacyProfile == null) continue;
                
                var groupName = legacyProfile.Name;
                legacyProfile.Name = "Основной";
                Profiles.Add(new GroupModel
                {
                    Name = groupName,
                    SubProfiles = [legacyProfile]
                });
            }
        }

        // if (Profiles.Count == 0)
        // {
        //     var wows = await registryService.GetWows();
        //     
        //     // create Default Profile;
        //
        //     var wow = wows.FirstOrDefault();
        //
        //     if (wow is { Exists: true })
        //     {
        //         var newProfile = new ProfileModel
        //         {
        //             Name = "Основной",
        //             Types = [],
        //             InstallLocation = wow.FullName,
        //             IsForceInstall = true,
        //             IsForceUpdate = true
        //         };
        //
        //         var newProfileGroup = new GroupModel
        //         {
        //             Name = CurrentProfile,
        //             SubProfiles = [newProfile]
        //         };
        //
        //         Profiles.Add(newProfileGroup);
        //         await SaveProfileAsync(newProfileGroup);
        //     }
        // }
        
        if (string.IsNullOrEmpty(CurrentProfile))
        {
            var curProfile = Profiles.FirstOrDefault();
            if (curProfile != null)
            {
                CurrentProfile = curProfile.Name;
            }
        }
        else
        {
            var curProfile = Profiles.FirstOrDefault(p => p.Name == CurrentProfile);
            if (curProfile == null)
            {
                curProfile = Profiles.FirstOrDefault();
                if (curProfile != null)
                {
                    CurrentProfile = curProfile.Name;
                }
            }
        }
    }
    
    public async Task SaveProfileAsync(GroupModel profileGroup, CancellationToken cancellationToken = default)
    {
        var name = Assembly.GetExecutingAssembly().GetName().Name;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name!);


        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter() }
        };

        var data = JsonSerializer.Serialize(profileGroup, options);
        await File.WriteAllTextAsync(Path.Combine(dir, $"{profileGroup.Name}.prof"), data, cancellationToken);
    }

    public Task SaveProfileAsync(ProfileModel profile, CancellationToken cancellationToken = default)
    {
        var profileGroup = Profiles.FirstOrDefault(group => group.SubProfiles.Contains(profile));
        return profileGroup == null
            ? Task.FromException(new InvalidOperationException("Подпрофиль не принадлежит ни одной группе."))
            : SaveProfileAsync(profileGroup, cancellationToken);
    }
}

public partial class UpdateInfoModel : ViewModelBase
{
    public UpdateInfoModel()
    {
        Type = ETypeInterval.Minutes;
        Interval = 60;
    }

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial ETypeInterval Type { get; set; }

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial int Interval { get; set; }

    public TimeSpan GetTimeInterval()
    {
        var time = Type switch
        {
            //ETypeInterval.Milliseconds => TimeSpan.FromMilliseconds(Interval),
            ETypeInterval.Minutes => TimeSpan.FromMinutes(Interval),
            ETypeInterval.Seconds => TimeSpan.FromSeconds(Interval),
            ETypeInterval.Hours => TimeSpan.FromHours(Interval),
            ETypeInterval.Days => TimeSpan.FromDays(Interval),
            _ => TimeSpan.FromMinutes(Interval)
        };

        return time;
    }
}

public enum ETypeInterval
{
    //[Description("Милисекунды")]
    //Milliseconds,

    [Description("Секунды")]
    Seconds,

    [Description("Минуты")]
    Minutes,

    [Description("Часы")]
    Hours,

    [Description("Дни")]
    Days
}
