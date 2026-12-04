# ImageClassifier

ImageClassifier is a Windows desktop app that identifies daisies, sunflowers, dandelions, roses, and tulips in photos. The app uses a trained ML.NET model and runs predictions locally.

## Use the app

Download the Windows x64 ZIP from [Releases](https://github.com/Ohualtex/ImageClassifier/releases), extract it, and run `ImageClassifier.exe`. The ZIP includes the .NET runtime.

Select **Open image** or drop a JPG, JPEG, PNG, or BMP file onto the preview area. The results panel lists all flower types by model score and highlights the predicted category. It appears beside the photo in wide windows and below it in compact windows. Scroll the list if it needs more room.

Starting with v1.0.0, the app downloads the flower model from GitHub on first launch if a local copy is unavailable. You can preview a photo while the model downloads. The app checks the download's size and SHA-256 before caching it in `%LOCALAPPDATA%\ImageClassifier\models`. Later launches can classify photos offline. If the download fails, select **Retry download** in the results panel.

For offline setup, download the [flower model ZIP from v1.0.0](https://github.com/Ohualtex/ImageClassifier/releases/download/v1.0.0/ImageClassifier-flowers-5class-v1.zip). Save it as `models/flowers.zip` next to `ImageClassifier.exe`.

## Screenshots

### Daisy in a compact window

![ImageClassifier predicting Daisy from a photo of a daisy with a butterfly](docs/screenshots/daisy.png)

### Sunflower in a wide window

![ImageClassifier predicting Sunflower from a photo of a yellow sunflower](docs/screenshots/sunflower.png)

The example photos are by [Liam Moloney](https://www.flickr.com/photos/tir_na_nog/4890424315/) and [Forsaken Fotos](https://www.flickr.com/photos/55229469@N07/14678298676/), respectively, under [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/). The screenshots show the photos scaled to fit the app.

## Build and run from source

You need Windows x64 and the .NET 10 SDK.

```powershell
dotnet build ImageClassifier.slnx -c Release
```

Run the app from the repository root.

```powershell
dotnet run --project src/ImageClassifier -c Release
```

To train your own model, download and extract the [flower_photos dataset](https://www.tensorflow.org/tutorials/images/classification#download_and_explore_the_dataset), then run the trainer. Replace the dataset path with the location of your extracted folder.

```powershell
dotnet run --project src/ImageClassifier.Trainer -c Release -- "C:\path\to\flower_photos" "artifacts\models\flowers.zip"
```

The app copies `artifacts/models/flowers.zip` into its output directory when that file is present. A bundled model takes priority over the downloaded copy.

## Training

The trainer uses the `daisy`, `sunflowers`, `dandelion`, `roses`, and `tulips` folders in TensorFlow's flower photos dataset. It selects 200 unique JPGs per category using a fixed seed, with 160 for training and 40 held out for testing per category. The images are resized to fit a 224 × 224 input. A pretrained ResNet18 extracts image features through ONNX Runtime, and ML.NET trains a maximum entropy classifier on those features. Training uses the CPU on Windows x64.

Training data and the generated model are kept outside the Git history. See the dataset archive for photo attribution and licensing.

The five-class model correctly classified 168 of 200 held-out photos (84.0%).

| Class | Correct predictions |
| --- | ---: |
| Daisy | 34 / 40 |
| Sunflower | 35 / 40 |
| Dandelion | 35 / 40 |
| Rose | 32 / 40 |
| Tulip | 32 / 40 |

## Project structure

| Project | Role |
| --- | --- |
| `src/ImageClassifier` | WinForms preview and prediction interface |
| `src/ImageClassifier.Core` | Model loading and prediction |
| `src/ImageClassifier.Trainer` | Dataset split, ML.NET training, and test evaluation |

## Limitations

The model covers five categories. A different flower or an unrelated photo can still produce one of the known labels. The scores show the model's output across the five known categories.
