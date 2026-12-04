#include "color_math.hpp"
#include "common.hpp"

#include <Imath/half.h>
#include <OpenEXR/ImfChannelList.h>
#include <OpenEXR/ImfChromaticities.h>
#include <OpenEXR/ImfCompression.h>
#include <OpenEXR/ImfFrameBuffer.h>
#include <OpenEXR/ImfHeader.h>
#include <OpenEXR/ImfInputFile.h>
#include <OpenEXR/ImfOutputFile.h>
#include <OpenEXR/ImfStandardAttributes.h>
#include <OpenEXR/ImfThreading.h>

#include <stdexcept>
#include <vector>

namespace truehdr {

namespace {

Imf::Compression to_imf_compression(truehdr_exr_compression_t c) {
    switch (c) {
        case TRUEHDR_EXR_NONE: return Imf::NO_COMPRESSION;
        case TRUEHDR_EXR_RLE: return Imf::RLE_COMPRESSION;
        case TRUEHDR_EXR_ZIPS: return Imf::ZIPS_COMPRESSION;
        case TRUEHDR_EXR_ZIP: return Imf::ZIP_COMPRESSION;
        case TRUEHDR_EXR_PIZ: return Imf::PIZ_COMPRESSION;
        case TRUEHDR_EXR_PXR24: return Imf::PXR24_COMPRESSION;
        case TRUEHDR_EXR_B44: return Imf::B44_COMPRESSION;
        case TRUEHDR_EXR_B44A: return Imf::B44A_COMPRESSION;
        case TRUEHDR_EXR_DWAA: return Imf::DWAA_COMPRESSION;
        case TRUEHDR_EXR_DWAB: return Imf::DWAB_COMPRESSION;
        case TRUEHDR_EXR_HTJ2K256: return Imf::HTJ2K256_COMPRESSION;
        case TRUEHDR_EXR_HTJ2K32: return Imf::HTJ2K32_COMPRESSION;
        case TRUEHDR_EXR_J2K: return Imf::HTJ2K256_COMPRESSION;
        case TRUEHDR_EXR_LJ2K: return Imf::LJ2K_COMPRESSION;
        default: return Imf::LJ2K_COMPRESSION;
    }
}

void ensure_exr_threads() {
    static const bool init = [] {
        Imf::setGlobalThreadCount(hardware_threads());
        return true;
    }();
    (void)init;
}

}  // namespace

void encode_hdr_exr_file(
    const ImageRGB16& hdr,
    const std::filesystem::path& out,
    truehdr_exr_compression_t compression,
    float dwa_level) {
    ensure_exr_threads();
    if (out.has_parent_path()) std::filesystem::create_directories(out.parent_path());

    const auto& lut = pq_eotf_lut();
    const size_t npix = static_cast<size_t>(hdr.width) * hdr.height;
    std::vector<Imath::half> r_buf(npix);
    std::vector<Imath::half> g_buf(npix);
    std::vector<Imath::half> b_buf(npix);
    for (size_t i = 0; i < npix; ++i) {
        r_buf[i] = Imath::half(lut[hdr.pixels[3 * i + 0]]);
        g_buf[i] = Imath::half(lut[hdr.pixels[3 * i + 1]]);
        b_buf[i] = Imath::half(lut[hdr.pixels[3 * i + 2]]);
    }

    Imf::Header header(static_cast<int>(hdr.width), static_cast<int>(hdr.height));
    const Imf::Compression comp = to_imf_compression(compression);
    header.compression() = comp;
    if (comp == Imf::DWAA_COMPRESSION || comp == Imf::DWAB_COMPRESSION) {
        Imf::addDwaCompressionLevel(header, dwa_level > 0.0f ? dwa_level : 45.0f);
    }

    // ITU-R BT.2020 chromaticities + BT.2408 diffuse whiteLuminance = 203.0 nits
    Imf::Chromaticities rec2020(
        Imath::V2f(0.708f, 0.292f),
        Imath::V2f(0.170f, 0.797f),
        Imath::V2f(0.131f, 0.046f),
        Imath::V2f(0.3127f, 0.3290f));
    Imf::addChromaticities(header, rec2020);
    Imf::addWhiteLuminance(header, kSdrWhiteNits);

    header.channels().insert("R", Imf::Channel(Imf::HALF));
    header.channels().insert("G", Imf::Channel(Imf::HALF));
    header.channels().insert("B", Imf::Channel(Imf::HALF));

    const std::string out_utf8 = reinterpret_cast<const char*>(out.u8string().c_str());
    Imf::OutputFile file(out_utf8.c_str(), header);

    Imf::FrameBuffer fb;
    const size_t x_stride = sizeof(Imath::half);
    const size_t y_stride = sizeof(Imath::half) * hdr.width;
    fb.insert("R", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(r_buf.data()), x_stride, y_stride));
    fb.insert("G", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(g_buf.data()), x_stride, y_stride));
    fb.insert("B", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(b_buf.data()), x_stride, y_stride));
    file.setFrameBuffer(fb);
    file.writePixels(static_cast<int>(hdr.height));
}

void recompress_exr_file(
    const std::filesystem::path& input_exr,
    const std::filesystem::path& out_exr,
    truehdr_exr_compression_t compression,
    float dwa_level) {
    ensure_exr_threads();
    if (out_exr.has_parent_path()) std::filesystem::create_directories(out_exr.parent_path());

    const std::string in_utf8 = reinterpret_cast<const char*>(input_exr.u8string().c_str());
    Imf::InputFile in_file(in_utf8.c_str());
    const Imf::Header& in_hdr = in_file.header();
    const Imath::Box2i dw = in_hdr.dataWindow();
    const int width = dw.max.x - dw.min.x + 1;
    const int height = dw.max.y - dw.min.y + 1;
    const size_t npix = static_cast<size_t>(width) * height;

    std::vector<Imath::half> r_buf(npix);
    std::vector<Imath::half> g_buf(npix);
    std::vector<Imath::half> b_buf(npix);

    const size_t x_stride = sizeof(Imath::half);
    const size_t y_stride = sizeof(Imath::half) * static_cast<size_t>(width);
    const ptrdiff_t base_off = -static_cast<ptrdiff_t>(dw.min.x) * static_cast<ptrdiff_t>(x_stride)
                               - static_cast<ptrdiff_t>(dw.min.y) * static_cast<ptrdiff_t>(y_stride);

    Imf::FrameBuffer in_fb;
    in_fb.insert("R", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(r_buf.data()) + base_off, x_stride, y_stride));
    in_fb.insert("G", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(g_buf.data()) + base_off, x_stride, y_stride));
    in_fb.insert("B", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(b_buf.data()) + base_off, x_stride, y_stride));
    in_file.setFrameBuffer(in_fb);
    in_file.readPixels(dw.min.y, dw.max.y);

    Imf::Header out_hdr(width, height);
    const Imf::Compression comp = to_imf_compression(compression);
    out_hdr.compression() = comp;
    if (comp == Imf::DWAA_COMPRESSION || comp == Imf::DWAB_COMPRESSION) {
        Imf::addDwaCompressionLevel(out_hdr, dwa_level > 0.0f ? dwa_level : 45.0f);
    }
    if (Imf::hasChromaticities(in_hdr)) {
        Imf::addChromaticities(out_hdr, Imf::chromaticities(in_hdr));
    }
    if (Imf::hasWhiteLuminance(in_hdr)) {
        Imf::addWhiteLuminance(out_hdr, Imf::whiteLuminance(in_hdr));
    }

    out_hdr.channels().insert("R", Imf::Channel(Imf::HALF));
    out_hdr.channels().insert("G", Imf::Channel(Imf::HALF));
    out_hdr.channels().insert("B", Imf::Channel(Imf::HALF));

    const std::string out_utf8 = reinterpret_cast<const char*>(out_exr.u8string().c_str());
    Imf::OutputFile out_file(out_utf8.c_str(), out_hdr);
    Imf::FrameBuffer out_fb;
    out_fb.insert("R", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(r_buf.data()), x_stride, y_stride));
    out_fb.insert("G", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(g_buf.data()), x_stride, y_stride));
    out_fb.insert("B", Imf::Slice(Imf::HALF, reinterpret_cast<char*>(b_buf.data()), x_stride, y_stride));
    out_file.setFrameBuffer(out_fb);
    out_file.writePixels(height);
}

}  // namespace truehdr
