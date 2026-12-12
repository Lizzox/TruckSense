# Third-party notices

## DualSense 3D model — CC BY 4.0

**PS5 Controller** by **Taohid Animation**. Original: https://sketchfab.com/3d-models/ps5-controller-b7bb9c5102a04cb0b1966c6d02bad7d6 — creator: https://sketchfab.com/taohidanimation — license: https://creativecommons.org/licenses/by/4.0/

The separated interactive GLB comes from the DualSense Controller project by Kollynce / SafaElmali: https://github.com/Kollynce/dualsense-controller at commit `bf606f192bd2ba0ff6462b8939c5a304cb2ede94`. The model's attribution and modification notice are retained in `licenses/DualSense-Model-ATTRIBUTION.md`. Upstream split controls and preserved geometry, UVs and embedded textures. TruckSense leaves the GLB bytes unchanged; its own renderer adds lighting/material adjustments, moving controls, geometric button legends, orbit/zoom and LED visualization. No upstream application JavaScript or analytics is included.

Since 0.5 the shipped app uses a fixed PNG render derived from this GLB, with adjusted lighting, materials and button legends. The original GLB and optional Three.js/WebView2 render tool remain in the source repository only. No browser renderer or moving controls run inside the app.

The GLB and derived PNG remain under **CC BY 4.0**, independently of TruckSense's MIT source license. Attribution is accessible through the `i` control beside the model and in this notice. This is a community visualization, not an official Sony asset or dimensional CAD reference.

## Three.js 0.180.0 — MIT

Copyright 2010-2025 three.js authors. Locally bundled renderer and required official add-ons. Complete notice: `licenses/ThreeJS-LICENSE.txt`, also retained alongside the bundled modules. https://github.com/mrdoob/three.js

## Microsoft.Web.WebView2 1.0.4370.26

Copyright Microsoft Corporation. Used only by the optional source asset-export tool. The SDK's redistributable components use the terms in `licenses/WebView2-LICENSE.txt`. Exporting a new model image requires WebView2 Runtime; running TruckSense 0.5 does not. https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4370.26

## HidSharp 2.1.0

HID transport dependency. Copyright 2010-2019 James F. Bellinger (package version 2.1.0). Distributed under the Apache License 2.0. Project: https://www.zer7.com/software/hidsharp — upstream license: https://www.zer7.com/files/oss/hidsharp/LICENSE.txt

The upstream notice is included in `licenses/HidSharp-LICENSE.txt`; the complete Apache license is in `licenses/Apache-2.0.txt`.

## RenCloud/scs-sdk-plugin

The shared-memory layout in `TelemetryDecoder` follows plugin revision 12 of https://github.com/RenCloud/scs-sdk-plugin (reference commit recorded in VALIDATION.md). The plugin binary and SDK headers are not bundled. Original MIT notice:

The MIT License (MIT)

Copyright (c) 2014 Hans

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of
the Software, and to permit persons to whom the Software is furnished to do so,
subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

## Microsoft .NET runtime

Self-contained Windows packages include Microsoft .NET 8 and Windows Desktop runtime files. Their license and notices are included in the binary package. https://github.com/dotnet/runtime

## Protocol references

Sony HID protocol field positions were checked against public protocol documentation and the Linux PlayStation HID driver. No Linux driver code is included. Trigger feedback encoding follows the publicly documented ten-zone DualSense feedback format.
