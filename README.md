# ImageClassifier

ImageClassifier is a Windows desktop app that identifies daisies, sunflowers, dandelions, roses, and tulips in photos. The app uses a trained ML.NET model and runs predictions locally.

## Use the app

Select **Open image** and choose a JPG, PNG, or BMP file. The photo opens on the left. The predicted category and its model score appear on the right.

## Screenshots

### Daisy

![ImageClassifier predicting Daisy from a photo of a daisy with a butterfly](docs/screenshots/daisy.png)

### Sunflower

![ImageClassifier predicting Sunflower from a photo of a yellow sunflower](docs/screenshots/sunflower.png)

The example photos are by [Liam Moloney](https://www.flickr.com/photos/tir_na_nog/4890424315/) and [Forsaken Fotos](https://www.flickr.com/photos/55229469@N07/14678298676/), respectively, under [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/). The screenshots show the photos scaled to fit the app.

## Build and run from source

You need Windows x64 and the .NET 10 SDK.

```powershell
dotnet build ImageClassifier.slnx -c Release
```

Generate the model before launching the app. Download and extract the [flower_photos dataset](https://www.tensorflow.org/tutorials/images/classification#download_and_explore_the_dataset), then run these commands from the repository root. Replace the dataset path with the location of your extracted folder.

```powershell
dotnet run --project src/ImageClassifier.Trainer -c Release -- "C:\path\to\flower_photos" "artifacts\models\flowers.zip"
dotnet run --project src/ImageClassifier -c Release
```

The app project copies the generated model into its output directory. When the model is missing, the app can still preview a photo and shows an error in the results area.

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

The model covers five categories. A different flower or an unrelated photo can still produce one of the known labels. The displayed score is the model output for that selected category.
