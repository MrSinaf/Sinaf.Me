using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using Sinaf.Me.Data;
using Sinaf.Me.Data.Web;

namespace Sinaf.Me.Components.Pages.Blogs;

public partial class Edit : ComponentBase
{
	[Parameter] public long Id { get; set; }
	
	private readonly List<string> resources = [];
	
	private Blog? blog;
	private bool notFound;
	private bool isModified;
	private string blogContent = string.Empty;
	private CancellationTokenSource? contentDebounce;
	
	protected override async Task OnParametersSetAsync()
	{
		await using var context = new WebDbContext();
		blog = await context.Blogs.FirstOrDefaultAsync(x => x.Id == Id);
		blogContent = blog?.Content ?? string.Empty;
		notFound = blog == null;
		
		
		var files = Directory.GetFileSystemEntries(
			Path.Combine(Env.WebRootPath, "blogs", blog.Id.ToString())
		);
		
		foreach (var file in files)
		{
			var name = Path.GetRelativePath(Env.WebRootPath + $"/blogs/{blog.Id}", file)
						   .Replace("\\", "/");
			
			if (name != "thumbnail.png")
				resources.Add(name);
		}
	}
	
	private async Task OnSaveClick()
	{
		await using var context = new WebDbContext();
		context.Update(blog!);
		await context.SaveChangesAsync();
		isModified = false;
	}
	
	private async Task OnPublishClick()
	{
		await using var context = new WebDbContext();
		blog!.Published = !blog.Published;
		blog!.PublishAt = DateTime.Now;
		context.Attach(blog);
		context.Entry(blog).Property(x => x.Published).IsModified = true;
		context.Entry(blog).Property(x => x.PublishAt).IsModified = true;
		await context.SaveChangesAsync();
	}
	
	private async Task OnContentInput(ChangeEventArgs args)
	{
		isModified = true;
		
		if (contentDebounce is not null)
		{
			await contentDebounce.CancelAsync();
			contentDebounce.Dispose();
		}
		contentDebounce = new CancellationTokenSource();
		
		try
		{
			await Task.Delay(500, contentDebounce.Token);
			blog!.Content = args.Value?.ToString() ?? string.Empty;
		}
		catch (TaskCanceledException) { }
	}
	
	private async Task UploadImage(InputFileChangeEventArgs e)
	{
		var file = e.File;
		if (file.ContentType != "image/png")
			return;
		
		int id;
		do {
			id = Random.Shared.Next(10000, 99999);
		} while (resources.Contains($"{id}.png"));
		
		var blogDirectory = Path.Combine(Env.WebRootPath, "blogs", blog.Id.ToString());
		var filePath = Path.Combine(blogDirectory, $"{id}.png");
		
		await using var stream = file.OpenReadStream(maxAllowedSize:10_485_760); // Max 10Mo
		await using var destinationStream = File.Create(filePath);
		await stream.CopyToAsync(destinationStream);
		resources.Add($"{id}.png");
	}
	
	private void RemoveImage(string id)
	{
		var blogDirectory = Path.Combine(Env.WebRootPath, "blogs", blog.Id.ToString());
		File.Delete(Path.Combine(blogDirectory, id));
		resources.Remove($"{id}.png");
	}
}