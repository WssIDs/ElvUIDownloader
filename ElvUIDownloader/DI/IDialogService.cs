namespace ElvUIDownloader.DI;

public class DialogResult
{
    public bool Result { get; set; }
}

public class OpenFolderDialogResult : DialogResult
{
    /// <summary>
    /// 
    /// </summary>
    public string? SelectedDirectory { get; set; }
}

public class OpenFileDialogResult : DialogResult
{
    /// <summary>
    /// 
    /// </summary>
    public string? SelectedFileName { get; set; }
}