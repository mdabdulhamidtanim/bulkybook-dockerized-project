using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Start.DataAccess.Repository.IRepository;
using Start.Models;
using Start.Models.ViewModels;
using Start.Utility;

namespace Start.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = SD.Role_Admin)]
    public class ProductController : Controller
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public ProductController(
            IUnitOfWork unitOfWork,
            IWebHostEnvironment webHostEnvironment)
        {
            _unitOfWork = unitOfWork;
            _webHostEnvironment = webHostEnvironment;
        }

        public IActionResult Index()
        {
            var products = _unitOfWork.Product
                .GetAll(includeProperties: "Category")
                .ToList();

            return View(products);
        }

        public IActionResult Upsert(int? id)
        {
            ProductVM productVM = new()
            {
                CategoryList = _unitOfWork.Category.GetAll()
                    .Select(u => new SelectListItem
                    {
                        Text = u.Name,
                        Value = u.Id.ToString()
                    }),
                Product = new Product()
            };

            if (id == null || id == 0)
            {
                return View(productVM);
            }

            productVM.Product = _unitOfWork.Product
                .Get(u => u.Id == id, includeProperties: "ProductImages");

            return View(productVM);
        }

        // =============================
        // UPSERT (CREATE / UPDATE)
        // =============================
        [HttpPost]
        public IActionResult Upsert(ProductVM productVM, List<IFormFile> files)
        {
            if (!ModelState.IsValid)
            {
                productVM.CategoryList = _unitOfWork.Category.GetAll()
                    .Select(u => new SelectListItem
                    {
                        Text = u.Name,
                        Value = u.Id.ToString()
                    });

                return View(productVM);
            }

            if (productVM.Product.Id == 0)
            {
                _unitOfWork.Product.Add(productVM.Product);
            }
            else
            {
                _unitOfWork.Product.Update(productVM.Product);
            }

            _unitOfWork.Save();

            // =============================
            // IMAGE UPLOAD (FIXED)
            // =============================
            if (files != null && files.Count > 0)
            {
                string wwwRootPath = _webHostEnvironment.WebRootPath;

                foreach (IFormFile file in files)
                {
                    string fileName = Guid.NewGuid() + Path.GetExtension(file.FileName);

                    // Physical path (file system)
                    string productFolder = Path.Combine(
                        wwwRootPath,
                        "images",
                        "products",
                        "product-" + productVM.Product.Id
                    );

                    if (!Directory.Exists(productFolder))
                    {
                        Directory.CreateDirectory(productFolder);
                    }

                    string physicalPath = Path.Combine(productFolder, fileName);

                    using (var stream = new FileStream(physicalPath, FileMode.Create))
                    {
                        file.CopyTo(stream);
                    }

                    // URL path (browser-safe)
                    ProductImage productImage = new()
                    {
                        ImageUrl = "/images/products/product-"
                                   + productVM.Product.Id
                                   + "/"
                                   + fileName,
                        ProductId = productVM.Product.Id
                    };

                    _unitOfWork.ProductImage.Add(productImage);
                }

                _unitOfWork.Save();
            }

            TempData["success"] = "Product created/updated successfully";
            return RedirectToAction(nameof(Index));
        }

        // =============================
        // API CALLS
        // =============================
        #region API CALLS

        [HttpGet]
        public IActionResult GetAll()
        {
            var products = _unitOfWork.Product
                .GetAll(includeProperties: "Category")
                .ToList();

            return Json(new { data = products });
        }

        [HttpDelete]
        public IActionResult Delete(int? id)
        {
            var product = _unitOfWork.Product.Get(u => u.Id == id);
            if (product == null)
            {
                return Json(new { success = false, message = "Error while deleting" });
            }

            string productFolder = Path.Combine(
                _webHostEnvironment.WebRootPath,
                "images",
                "products",
                "product-" + id
            );

            if (Directory.Exists(productFolder))
            {
                foreach (var file in Directory.GetFiles(productFolder))
                {
                    System.IO.File.Delete(file);
                }

                Directory.Delete(productFolder);
            }

            _unitOfWork.Product.Remove(product);
            _unitOfWork.Save();

            return Json(new { success = true, message = "Delete Successful" });
        }

        public IActionResult DeleteImage(int imageId)
        {
            var image = _unitOfWork.ProductImage.Get(u => u.Id == imageId);
            if (image == null)
            {
                return NotFound();
            }

            int productId = image.ProductId;

            if (!string.IsNullOrEmpty(image.ImageUrl))
            {
                string physicalPath = Path.Combine(
                    _webHostEnvironment.WebRootPath,
                    image.ImageUrl.TrimStart('/')
                );

                if (System.IO.File.Exists(physicalPath))
                {
                    System.IO.File.Delete(physicalPath);
                }
            }

            _unitOfWork.ProductImage.Remove(image);
            _unitOfWork.Save();

            TempData["success"] = "Image deleted successfully";
            return RedirectToAction(nameof(Upsert), new { id = productId });
        }

        #endregion
    }
}
