using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Application;
using PdfSharp.Drawing;
namespace InstrumentPortal.Infrastructure;
public sealed class ImageInspector:IImageInspector {
 public (int Width,int Height) Dimensions(Stream stream) {
  try {
   using var image=XImage.FromStream(stream);var width=image.PixelWidth;var height=image.PixelHeight;
   if(width<=0||height<=0||width>12000||height>12000||(long)width*height>36_000_000) throw new ValidationException("Imagem excede o limite de 36 megapixels.");
   return(width,height);
  }catch(ValidationException){throw;}catch(Exception ex){throw new ValidationException("Não foi possível ler a imagem PNG/JPEG.",ex);}
 }
}
